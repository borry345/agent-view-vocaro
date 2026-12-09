using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AgentView.Core.Contracts;
using AgentView.Core.Game;
using AgentView.Core.Logging;
using AgentView.Core.Sessions;
using AgentView.Core.Types;

namespace AgentView.Core.Catchup;

/// <summary>F18 catch-up for app start and gate reopen (the same procedure, L1). Engine is the only caller (5.2). UI thread only;
/// the ingest worker is not running or is paused while this runs (F17).</summary>
public static class CatchupRunner
{
    private const string LogCategory = "Sess";

    /// <summary>
    /// Runs F18 steps 1 to 6 against state:
    /// (1) events before save.ingest.event_cursor are replayed in State mode (app start only: skipped when the tracker already
    /// knows sessions, i.e. a gate reopen), links of sessions still open at the cursor are restored, then events after the cursor
    /// (events.Poll) are replayed in Catchup mode; (2) transcripts are read with a full walk; (3) hook events and transcript signals
    /// run as one ts-ordered stream with SessionTracker.Tick(ts) before every item and Tick(nowMs) at the end, currency is credited
    /// for every session except the saved null sessions (no xp, no off-duty bonus), and the dorm upgrade completion, session_end
    /// (+ folder regular) of sessions assigned before the gap and one absence_summary are recorded in time order;
    /// (4) sessions still open are resumed (saved link: Resumed, cut = now) or assigned (StartupInflight, cut = now) and get
    /// session_start when R16 allows; (5) chronicle days follow each event time (Chronicle.Record); (6) the applied cursors move
    /// into save.ingest, the save is flushed, and only then are old event files pruned.
    /// </summary>
    public static CatchupReport Run(GameState state, IEventSource events, ITranscriptSource transcripts, ISaveFlusher flusher, long nowMs,
                                    Action<IReadOnlyList<HookEvent>, ScanBatch>? observe = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(transcripts);
        ArgumentNullException.ThrowIfNull(flusher);

        SaveModel save = state.Save;
        SessionTracker sessions = state.Sessions;
        var nullAtStart = new HashSet<string>(save.NullSessions.Select(n => n.Sid), StringComparer.Ordinal);
        int eventsReplayed = 0;

        // Step 1, state-only part: rebuild session state up to the cursor without side effects (TA1-8, K3).
        if (!sessions.HasSessions && save.Ingest.EventCursor is EventCursor until)
        {
            foreach (HookEvent ev in events.ReplayAll(until).OrderBy(e => e.Ts))
            {
                sessions.Tick(ev.Ts);
                sessions.ApplyEvent(ev, ApplyMode.State);
                eventsReplayed++;
            }
        }

        RestoreOpenLinks(state);

        // Step 1 catch-up part and step 2.
        IReadOnlyList<HookEvent> afterCursor = events.Poll();
        ScanBatch scan = transcripts.Poll(nowMs, fullWalk: true);
        sessions.ObserveScan(scan.CwdSeen, scan.Headless);
        observe?.Invoke(afterCursor, scan);

        // Step 3: one ts-ordered stream; hook events win ties (TECH F1 "hook beats transcript").
        var run = new RunContext(state);
        var stream = afterCursor.Select((ev, i) => (Ts: ev.Ts, Order: 0, Index: i, Ev: (HookEvent?)ev, Sig: (TranscriptSignal?)null))
            .Concat(scan.Signals.Select((sig, i) => (Ts: sig.Ts, Order: 1, Index: i, Ev: (HookEvent?)null, Sig: (TranscriptSignal?)sig)))
            .OrderBy(x => x.Ts).ThenBy(x => x.Order).ThenBy(x => x.Index)
            .ToList();
        foreach (var item in stream)
        {
            run.Handle(sessions.Tick(item.Ts));
            if (item.Ev is HookEvent ev)
            {
                run.Handle(sessions.ApplyEvent(ev, ApplyMode.Catchup));
                eventsReplayed++;
            }
            else
            {
                run.Handle(sessions.ApplySignals(new[] { item.Sig! }, ApplyMode.Catchup));
            }
        }

        run.Handle(sessions.Tick(nowMs));

        long credited = run.Credit(scan.Deltas, nullAtStart);
        run.CheckUpgrade(nowMs);
        run.AddAbsenceSummary();
        run.RecordInTimeOrder();

        // Step 4: sessions still open.
        foreach (SessionView view in sessions.View())
        {
            AssignOpen(state, view, nowMs);
        }

        // Step 6: applied cursors, flush, then prune.
        SaveIngestState(save, events, transcripts);
        flusher.FlushNow();
        if (save.Ingest.EventCursor is EventCursor saved)
        {
            events.Prune(nowMs, state.Data.Timing.Ingest.EventRetentionDays, saved);
        }

        var report = new CatchupReport(eventsReplayed, scan.Signals.Count, credited, run.SessionsClosed, run.AbsenceCount);
        AppLog.Write(LogLevel.Info, LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"Catch-up done: events {report.EventsReplayed}, signals {report.SignalsReplayed}, currency {report.CurrencyCredited}, closed {report.SessionsClosed}, absence {report.AbsenceSessionCount}."));
        return report;
    }

    // Links of sessions that are still open after the state-only replay become open assignments again (F2 (e) resumed).
    private static void RestoreOpenLinks(GameState state)
    {
        var open = new HashSet<string>(state.Sessions.View().Select(v => v.Sid), StringComparer.Ordinal);
        var links = state.Save.SessionLinks
            .Where(p => open.Contains(p.Key) && !state.Assignments.ContainsKey(p.Key))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        if (links.Count == 0)
        {
            return;
        }

        foreach (Assignment restored in state.Assigner.RestoreLinks(links))
        {
            state.OnAssigned(restored, CwdOf(state, restored.Sid));
        }
    }

    private static void AssignOpen(GameState state, SessionView view, long nowMs)
    {
        string sid = view.Sid;
        string cwd = CwdOf(state, sid);
        AssignOrigin origin = state.Assignments.ContainsKey(sid) ? AssignOrigin.Resumed : AssignOrigin.StartupInflight;
        Assignment assignment = state.Assigner.OnOpened(sid, cwd, nowMs, origin);
        SessionLink? previous = state.Save.SessionLinks.GetValueOrDefault(sid);
        state.OnAssigned(assignment, cwd);
        var opened = new SessionChange(ChangeKind.Opened, sid, null, nowMs, UnitState.Working);
        if (ChronicleRules.ChronicleEligible(opened, assignment, previous))
        {
            state.Chronicle.Record(ChronicleType.SessionStart, nowMs, assignment.CharId, SidParams(sid));
            state.MarkStartRecorded(sid);
        }
    }

    private static void SaveIngestState(SaveModel save, IEventSource events, ITranscriptSource transcripts)
    {
        save.Ingest.EventCursor = events.Cursor;
        TranscriptState transcriptState = transcripts.ExportState();
        save.Ingest.TranscriptCursors = new Dictionary<string, FileCursor>(transcriptState.Cursors, StringComparer.Ordinal);
        save.Ingest.SeenIds = new Dictionary<string, SeenIdEntry>(transcriptState.SeenIds, StringComparer.Ordinal);
        save.Ingest.LastIngestMs = transcriptState.LastIngestMs;
    }

    // Session cwd: the tracker's first observation, else the saved null-session cwd, else "".
    private static string CwdOf(GameState state, string sid)
    {
        string? cwd = state.Sessions.View().FirstOrDefault(v => v.Sid == sid)?.Cwd
                      ?? state.Save.NullSessions.FirstOrDefault(n => n.Sid == sid)?.Cwd;
        return cwd ?? string.Empty;
    }

    private static Dictionary<string, object> SidParams(string sid) => new() { [Chronicle.ParamSid] = sid };

    // Collects the catch-up side effects of one Run so they can be recorded in time order.
    private sealed class RunContext
    {
        private readonly GameState _state;
        private readonly Dictionary<string, long> _startedInGap = new(StringComparer.Ordinal);
        private readonly HashSet<string> _endedInGap = new(StringComparer.Ordinal);
        private readonly List<(long Ts, ChronicleType Type, string? CharId, Dictionary<string, object> Params)> _records = new();
        private long _lastGapEndTs;
        private long _absenceAmount;

        public RunContext(GameState state)
        {
            _state = state;
        }

        public int SessionsClosed { get; private set; }

        public int AbsenceCount => _endedInGap.Count;

        public void Handle(IReadOnlyList<SessionChange> changes)
        {
            foreach (SessionChange change in changes)
            {
                if (change.Aid != null)
                {
                    continue;
                }

                if (change.Kind == ChangeKind.Opened)
                {
                    if (!_state.Assignments.ContainsKey(change.Sid))
                    {
                        _startedInGap[change.Sid] = change.Ts;
                    }
                }
                else if (change.Kind == ChangeKind.Closed)
                {
                    HandleClosed(change);
                }
            }
        }

        // Currency only (no xp, C3): every session except the saved null sessions. Credited per session so the absence summary
        // gets the amount of sessions that started and ended in the gap; the remainder carries over, so the sum is exact.
        public long Credit(IReadOnlyList<TokenDelta> deltas, HashSet<string> savedNull)
        {
            long total = 0;
            Func<string, long, bool> isReal = (sid, _) => !savedNull.Contains(sid);
            foreach (IGrouping<string, TokenDelta> group in deltas.GroupBy(d => d.Sid, StringComparer.Ordinal))
            {
                long units = _state.Economy.CreditTokens(group.ToList(), isReal);
                total += units;
                if (_endedInGap.Contains(group.Key))
                {
                    _absenceAmount += units;
                }
            }

            return total;
        }

        // TA6-3: the completion time is read before CheckUpgrade clears the upgrade.
        public void CheckUpgrade(long nowMs)
        {
            long? doneAt = _state.Economy.UpgradeDoneAt();
            int? grade = _state.Economy.CheckUpgrade(nowMs);
            if (grade is int newGrade && doneAt is long at)
            {
                _records.Add((Math.Min(at, nowMs), ChronicleType.DormUpgrade, null,
                              new Dictionary<string, object> { ["grade"] = newGrade }));
            }
        }

        public void AddAbsenceSummary()
        {
            if (_endedInGap.Count == 0)
            {
                return;
            }

            _records.Add((_lastGapEndTs, ChronicleType.AbsenceSummary, null,
                          new Dictionary<string, object> { ["count"] = _endedInGap.Count, ["amount"] = _absenceAmount }));
        }

        public void RecordInTimeOrder()
        {
            foreach (var record in _records.OrderBy(r => r.Ts))
            {
                _state.Chronicle.Record(record.Type, record.Ts, record.CharId, record.Params);
            }
        }

        private void HandleClosed(SessionChange change)
        {
            string sid = change.Sid;
            SessionsClosed++;
            if (_state.Assignments.TryGetValue(sid, out Assignment? assignment))
            {
                // Started before the gap: session_end at the close time + folder regular (Release.RegularCwdKey), no off-duty
                // bonus (C2).
                SessionLink? link = _state.Save.SessionLinks.GetValueOrDefault(sid);
                if (ChronicleRules.ChronicleEligible(change, assignment, link))
                {
                    _records.Add((change.Ts, ChronicleType.SessionEnd, assignment.CharId, SidParams(sid)));
                }

                Release release = _state.Assigner.OnClosed(sid, change.Ts);
                _state.OnReleased(release, null);
                return;
            }

            if (_startedInGap.Remove(sid))
            {
                // Started and ended in the gap: counted into the single absence_summary, no regular update.
                _endedInGap.Add(sid);
                _lastGapEndTs = Math.Max(_lastGapEndTs, change.Ts);
                return;
            }

            if (_state.Save.NullSessions.Any(n => n.Sid == sid))
            {
                // A null session from before the gap ended: drop it from null_sessions (no chronicle, no regular).
                _state.OnReleased(new Release(sid, null, 0, change.Ts), null);
            }
        }
    }
}
