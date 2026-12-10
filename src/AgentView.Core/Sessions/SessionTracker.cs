using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Sessions;

/// <summary>R1 / R19 state machine: the only implementation of the session state transition table (TECH 5a).
/// Every time is an argument (hook ts, transcript ts, nowMs); the tracker never reads a clock. UI thread only, no locking (TECH 5c).
/// Change conventions: Opened/State carry the new state in SessionChange.State; Closed carries State = OffDuty and the state just
/// before off duty in PrevState (working/humming/bored = settle the turn bucket, asking/permission = discard, L5).</summary>
public sealed class SessionTracker
{
    // hook_mapping.json action names; this file is the only place that interprets the mapping (TA1-9).
    private const string ActionPermissionOpen = "permission_open";
    private const string ActionPermissionClose = "permission_close";
    private const string ActionTurnEnd = "turn_end";
    private const string ActionSessionEnd = "session_end";
    private const string ActionUnitAdd = "unit_add";
    private const string ActionUnitRemove = "unit_remove";
    private const string ActionIdleHint = "idle_hint";
    private const string ActionMetaOnly = "meta_only";
    private const string ActionTurnEndError = "turn_end_error";
    private const string NoKey = "";

    // AskUserQuestion also raises PermissionRequest; that hook line opens a question, not an approval (tech 04-F01).
    private const string AskTool = "AskUserQuestion";
    private const string HookAskKey = "hook";

    private readonly IReadOnlyList<HookRule> _rules;
    private readonly HashSet<string> _ignoredSessionIds;
    private readonly long _thresholdMs;
    private readonly long _hummingMs;
    private readonly long _graceMs;
    private readonly bool _headlessTurnEndFallback;
    private readonly Dictionary<string, Entry> _sessions = new(StringComparer.Ordinal);
    private long _openCounter;

    /// <summary>Creates a tracker from hook_mapping.json (event to action, ignored session ids, headless fallback flag) and
    /// timing.json (humming_min, off_duty_threshold_min = T, post_stop_grace_sec = G).</summary>
    public SessionTracker(HookMappingConfig mapping, TimingConfig timing)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(timing);
        if (timing.OffDutyThresholdMin <= 0 || timing.HummingMin <= 0 || timing.PostStopGraceSec < 0)
        {
            throw new ArgumentException("Timing values must be positive (grace may be zero).", nameof(timing));
        }

        _rules = mapping.Rules.ToList();
        _ignoredSessionIds = new HashSet<string>(mapping.IgnoredSessionIds, StringComparer.Ordinal);
        _thresholdMs = timing.OffDutyThresholdMin * 60_000L;
        _hummingMs = timing.HummingMin * 60_000L;
        _graceMs = timing.PostStopGraceSec * 1_000L;
        _headlessTurnEndFallback = mapping.HeadlessTurnEndFallback;
    }

    /// <summary>True when the tracker has seen at least one session (open or not). CatchupRunner uses it to tell a gate reopen
    /// (live state already built) from an app start (empty tracker that needs the state-only replay).</summary>
    public bool HasSessions => _sessions.Count > 0;

    /// <summary>Takes a transcript poll's first-seen cwd per sid (kept only when the session has no cwd yet, N22) and the
    /// runtime headless flags (SessionView.Headless; with hook_mapping.headless_turn_end_fallback a headless session hums on a
    /// transcript turn end alone). Unknown sids are remembered without opening a session.</summary>
    public void ObserveScan(IReadOnlyDictionary<string, string> cwdSeen, IReadOnlyDictionary<string, bool> headless)
    {
        ArgumentNullException.ThrowIfNull(cwdSeen);
        ArgumentNullException.ThrowIfNull(headless);
        foreach (KeyValuePair<string, string> pair in cwdSeen)
        {
            if (IsTracked(pair.Key))
            {
                CaptureCwd(GetOrAdd(pair.Key), pair.Value);
            }
        }

        foreach (KeyValuePair<string, bool> pair in headless)
        {
            if (IsTracked(pair.Key))
            {
                GetOrAdd(pair.Key).Headless = pair.Value;
            }
        }
    }

    /// <summary>Applies one hook event at ev.Ts. Thresholds already due at ev.Ts are applied first, so a session past T is closed
    /// (Closed, Ts = base + T) before the event reopens it (Opened). mode filters the returned changes:
    /// Live = all, Catchup = Opened/Closed only, State = none (state still changes).</summary>
    public IReadOnlyList<SessionChange> ApplyEvent(HookEvent ev, ApplyMode mode)
    {
        ArgumentNullException.ThrowIfNull(ev);
        if (!IsTracked(ev.Sid))
        {
            return Array.Empty<SessionChange>();
        }

        var changes = new List<SessionChange>();
        string? action = ResolveAction(ev);
        Entry seen = GetOrAdd(ev.Sid);
        seen.FirstHookTs = seen.FirstHookTs is long first ? Math.Min(first, ev.Ts) : ev.Ts;
        _sessions.TryGetValue(ev.Sid, out Entry? entry);
        if (entry != null && entry.IsOpen)
        {
            Expire(entry, ev.Ts, changes);
            if (entry.IsOpen && entry.PendingExitAt is long detected && ev.Ts > detected && action != ActionSessionEnd)
            {
                // A hook call newer than the detection means the agent lives: the vanished handle was not the agent (R42).
                entry.PendingExitAt = null;
            }
        }

        if (entry != null && !entry.IsOpen && entry.ExitClosedTs is long exitClosed && ev.Ts <= exitClosed
            && action is not (ActionMetaOnly or ActionSessionEnd or ActionIdleHint))
        {
            // The agent already died: older hook lines written late are leftovers, not a new start (TA1-31).
            return Filter(changes, mode);
        }

        if (action == ActionMetaOnly)
        {
            // SessionStart arrives before any prompt: it must neither open a session nor count as activity.
            Entry meta = GetOrAdd(ev.Sid);
            CaptureMeta(meta, ev);
            if (ev.SessionTitle != null)
            {
                meta.SessionTitle = ev.SessionTitle;
            }

            return Filter(changes, mode);
        }

        if (ev.Aid != null && ev.AgentType == string.Empty && action is ActionUnitAdd or ActionUnitRemove)
        {
            // Internal agents (agent_type == "") never become units and never touch a timer (TA1-23).
            return Filter(changes, mode);
        }

        if (action == ActionIdleHint)
        {
            if (entry != null && entry.IsOpen && ev.Aid == null)
            {
                CaptureCwd(entry, ev.Cwd);
                CaptureMeta(entry, ev);
                HandleIdleHint(entry, ev.Ts, changes);
            }

            return Filter(changes, mode);
        }

        if (action == ActionSessionEnd)
        {
            if (entry != null && entry.IsOpen)
            {
                CaptureCwd(entry, ev.Cwd);
                CaptureMeta(entry, ev);
                entry.LastEventTs = Math.Max(entry.LastEventTs, ev.Ts);
                Close(entry, ev.Ts, changes);
                entry.SessionEndTs = ev.Ts;
            }

            return Filter(changes, mode);
        }

        bool late = entry != null && !entry.IsOpen && entry.SessionEndTs is long endedAt && ev.Ts < endedAt;
        entry = EnsureOpen(entry, ev.Sid, ev.Ts, changes);
        entry.Error |= late;
        CaptureCwd(entry, ev.Cwd);
        CaptureMeta(entry, ev);
        entry.LastEventTs = Math.Max(entry.LastEventTs, ev.Ts);
        if (ev.Aid == null)
        {
            HandleMainEvent(entry, action, ev, changes);
        }
        else
        {
            HandleSubEvent(entry, action, ev, changes);
        }

        return Filter(changes, mode);
    }

    /// <summary>Applies transcript signals in the given order (the caller sorts them). Only Activity can open a session;
    /// AskOpen/AskClose/TurnEnd/Interrupted/Denied apply to open sessions only. AskClose counts only when its Ref closes an open
    /// ask. mode filters the result as in ApplyEvent.</summary>
    public IReadOnlyList<SessionChange> ApplySignals(IReadOnlyList<TranscriptSignal> sigs, ApplyMode mode)
    {
        ArgumentNullException.ThrowIfNull(sigs);
        var changes = new List<SessionChange>();
        foreach (TranscriptSignal sig in sigs)
        {
            ApplySignal(sig, changes);
        }

        return Filter(changes, mode);
    }

    /// <summary>R44: a transcript line that is not the last one failed to parse (Aid null = the session's main file, else that
    /// sub-agent's file). Sets the error flag on an open session or a live unit; unknown or closed sessions are ignored.
    /// The flag is not a state, so no change is returned.</summary>
    public IReadOnlyList<SessionChange> ApplyFaults(IReadOnlyList<ParseFault> faults, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(faults);
        foreach (ParseFault fault in faults)
        {
            if (!IsTracked(fault.Sid) || !_sessions.TryGetValue(fault.Sid, out Entry? entry) || !entry.IsOpen)
            {
                continue;
            }

            if (fault.Aid == null)
            {
                entry.Error = true;
            }
            else if (entry.Units.TryGetValue(fault.Aid, out Unit? unit))
            {
                unit.Error = true;
            }
        }

        return Array.Empty<SessionChange>();
    }

    /// <summary>R42: the watched agent process of a session vanished at exit.DetectedAtMs. The close waits G for a late SessionEnd
    /// or a hook event newer than the detection (the agent is alive then); after G the session closes at the detection time,
    /// Unplugged when it was working/asking/permission, Normal when it was humming/bored. Returns the closes already due at nowMs.</summary>
    public IReadOnlyList<SessionChange> ApplyAgentExits(IReadOnlyList<AgentExit> exits, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(exits);
        var changes = new List<SessionChange>();
        foreach (AgentExit exit in exits)
        {
            if (!IsTracked(exit.Sid) || !_sessions.TryGetValue(exit.Sid, out Entry? entry) || !entry.IsOpen)
            {
                continue;
            }

            entry.PendingExitAt = exit.DetectedAtMs;
            Expire(entry, nowMs, changes);
        }

        return changes.OrderBy(c => c.Ts).ToList();
    }

    /// <summary>Applies thresholds due at nowMs to every open session (bored, off duty, sub-agent expiry). Threshold closes carry
    /// Ts = base + T, not nowMs (K8). Returned changes are ordered by Ts; there is no mode, the caller discards them when needed.</summary>
    public IReadOnlyList<SessionChange> Tick(long nowMs)
    {
        var changes = new List<SessionChange>();
        foreach (Entry entry in _sessions.Values.Where(e => e.IsOpen).OrderBy(e => e.OpenOrder).ToList())
        {
            Expire(entry, nowMs, changes);
        }

        return changes.OrderBy(c => c.Ts).ToList();
    }

    /// <summary>Open (not off duty) sessions in open order. SessionView.MainState is the state value and DisplayState the state to
    /// show: Working while the main is humming and a sub-agent is working (TA1-6), else MainState. Units[0] is the main unit
    /// (number 1) and carries the displayed state too.</summary>
    public IReadOnlyList<SessionView> View()
    {
        return _sessions.Values
            .Where(e => e.IsOpen)
            .OrderBy(e => e.OpenOrder)
            .Select(ToView)
            .ToList();
    }

    private void ApplySignal(TranscriptSignal sig, List<SessionChange> changes)
    {
        ArgumentNullException.ThrowIfNull(sig);
        if (!IsTracked(sig.Sid))
        {
            return;
        }

        if (sig.Kind is SignalKind.ToolOpen or SignalKind.ToolClose)
        {
            // Tool open/close only feed the current tool (R48) and hook-silence rules; they never change state here.
            ApplyToolSignal(sig);
            return;
        }

        _sessions.TryGetValue(sig.Sid, out Entry? entry);
        if (entry != null && entry.IsOpen)
        {
            Expire(entry, sig.Ts, changes);
        }

        if (sig.Kind == SignalKind.Activity)
        {
            if (entry?.FirstHookTs == null)
            {
                // No hook event for this sid yet: transcript activity alone never opens a session (F1 5단계, R13-63).
                return;
            }

            if (!entry.IsOpen && entry.ExitClosedTs is long exitClosed && sig.Ts <= exitClosed)
            {
                return;
            }

            entry = EnsureOpen(entry, sig.Sid, sig.Ts, changes);
            entry.LastEventTs = Math.Max(entry.LastEventTs, sig.Ts);
            if (sig.Aid == null)
            {
                MainActivity(entry, sig.Ts, changes);
            }
            else
            {
                entry.LastActivityTs = Math.Max(entry.LastActivityTs, sig.Ts);
                if (entry.Units.TryGetValue(sig.Aid, out Unit? unit))
                {
                    unit.LastTs = Math.Max(unit.LastTs, sig.Ts);
                }
            }

            return;
        }

        if (entry == null || !entry.IsOpen)
        {
            return;
        }

        if (sig.Kind == SignalKind.AskClose && (sig.Aid != null || !entry.OpenAsks.Remove(sig.Ref ?? NoKey)))
        {
            // Every tool_result yields AskClose; only one paired with an open ask (same Ref) counts (I2 signal contract).
            return;
        }

        if (sig.Kind == SignalKind.AskClose)
        {
            entry.OpenAsks.Remove(HookAskKey);
        }

        entry.LastEventTs = Math.Max(entry.LastEventTs, sig.Ts);
        switch (sig.Kind)
        {
            case SignalKind.AskOpen:
                if (sig.Aid == null)
                {
                    entry.OpenAsks.Add(sig.Ref ?? NoKey);
                    if (entry.Main != UnitState.Permission)
                    {
                        SetMain(entry, UnitState.Asking, sig.Ts, changes);
                    }

                    changes.Add(new SessionChange(ChangeKind.FirstWait, entry.Sid, null, sig.Ts));
                }

                break;
            case SignalKind.AskClose:
                if (entry.OpenAsks.Count == 0 && entry.Main == UnitState.Asking && entry.Permissions.Count == 0)
                {
                    entry.LastActivityTs = Math.Max(entry.LastActivityTs, sig.Ts);
                    SetMain(entry, UnitState.Working, sig.Ts, changes);
                }

                break;
            case SignalKind.TurnEnd:
            case SignalKind.Interrupted:
                if (sig.Aid != null || entry.Main != UnitState.Working)
                {
                    // A second turn-end signal of the same turn (end_turn and turn_duration) lands here and is harmless.
                    break;
                }

                if (sig.Kind == SignalKind.TurnEnd && _headlessTurnEndFallback && entry.Headless)
                {
                    // hook_mapping.headless_turn_end_fallback (TECH F1, M3): -p sessions may never send Stop.
                    EnterHumming(entry, sig.Ts, sig.Ts, changes);
                }
                else
                {
                    // Auxiliary path (C5): only a later Notification(idle_prompt) turns this into humming.
                    entry.PendingTurnEndTs = sig.Ts;
                    entry.PendingTurnEndInterrupted = sig.Kind == SignalKind.Interrupted;
                }

                break;
            case SignalKind.Denied:
                ApplyDenied(entry, sig, changes);
                break;
        }
    }

    private void ApplyToolSignal(TranscriptSignal sig)
    {
        if (!_sessions.TryGetValue(sig.Sid, out Entry? entry) || !entry.IsOpen)
        {
            return;
        }

        List<(string Ref, string Name)>? tools = null;
        if (sig.Aid == null)
        {
            tools = entry.OpenTools;
        }
        else if (entry.Units.TryGetValue(sig.Aid, out Unit? unit))
        {
            tools = unit.OpenTools;
        }

        if (tools == null)
        {
            return;
        }

        string reference = sig.Ref ?? NoKey;
        tools.RemoveAll(t => t.Ref == reference);
        if (sig.Kind == SignalKind.ToolOpen && !string.IsNullOrEmpty(sig.ToolName))
        {
            tools.Add((reference, sig.ToolName));
        }
    }

    private void ApplyDenied(Entry entry, TranscriptSignal sig, List<SessionChange> changes)
    {
        if (sig.Aid != null)
        {
            if (entry.Units.TryGetValue(sig.Aid, out Unit? unit))
            {
                unit.Permissions.Clear();
                SetUnit(entry, unit, UnitState.Working, sig.Ts, changes);
            }

            return;
        }

        entry.Permissions.Clear();
        if (entry.Main == UnitState.Permission)
        {
            entry.LastActivityTs = Math.Max(entry.LastActivityTs, sig.Ts);
            SetMain(entry, UnitState.Working, sig.Ts, changes);
        }
    }

    private string? ResolveAction(HookEvent ev)
    {
        foreach (HookRule rule in _rules)
        {
            if (string.Equals(rule.Event, ev.Ev, StringComparison.Ordinal)
                && (rule.Kind == null || string.Equals(rule.Kind, ev.Kind, StringComparison.Ordinal)))
            {
                return rule.Action;
            }
        }

        return null;
    }

    private void HandleMainEvent(Entry entry, string? action, HookEvent ev, List<SessionChange> changes)
    {
        if (action is not (ActionTurnEnd or ActionTurnEndError))
        {
            entry.LastMainTs = Math.Max(entry.LastMainTs, ev.Ts);
        }

        switch (action)
        {
            case ActionPermissionOpen:
                entry.LastActivityTs = Math.Max(entry.LastActivityTs, ev.Ts);
                DropDeferredStop(entry, ev.Ts);
                entry.PendingTurnEndTs = null;
                if (ev.Tool == AskTool)
                {
                    entry.OpenAsks.Add(HookAskKey);
                    if (entry.Main != UnitState.Permission)
                    {
                        SetMain(entry, UnitState.Asking, ev.Ts, changes);
                    }
                }
                else
                {
                    entry.Permissions.Add(ev.Tool);
                    SetMain(entry, UnitState.Permission, ev.Ts, changes);
                }

                changes.Add(new SessionChange(ChangeKind.FirstWait, entry.Sid, null, ev.Ts));
                break;
            case ActionPermissionClose:
                if (ev.Tool == AskTool && entry.OpenAsks.Count > 0)
                {
                    entry.OpenAsks.Clear();
                    entry.LastActivityTs = Math.Max(entry.LastActivityTs, ev.Ts);
                    if (entry.Main == UnitState.Asking && entry.Permissions.Count == 0)
                    {
                        SetMain(entry, UnitState.Working, ev.Ts, changes);
                    }
                }
                else if (entry.Permissions.Remove(ev.Tool))
                {
                    entry.LastActivityTs = Math.Max(entry.LastActivityTs, ev.Ts);
                    if (entry.Main == UnitState.Permission && entry.Permissions.Count == 0)
                    {
                        SetMain(entry, entry.OpenAsks.Count > 0 ? UnitState.Asking : UnitState.Working, ev.Ts, changes);
                    }
                }
                else
                {
                    MainActivity(entry, ev.Ts, changes);
                }

                break;
            case ActionTurnEnd:
                if (entry.Main != UnitState.Humming && entry.Main != UnitState.Bored
                    && (ev.BgSubagents is > 0 || entry.Units.Count > 0))
                {
                    DeferStop(entry, ev.Ts, changes);
                }
                else
                {
                    EnterHumming(entry, ev.Ts, ev.Ts, changes);
                }

                break;
            case ActionTurnEndError:
                EnterHumming(entry, ev.Ts, ev.Ts, changes, completed: false);
                entry.Error = true;
                break;
            default:
                MainActivity(entry, ev.Ts, changes);
                break;
        }
    }

    private void HandleSubEvent(Entry entry, string? action, HookEvent ev, List<SessionChange> changes)
    {
        string aid = ev.Aid!;
        entry.Units.TryGetValue(aid, out Unit? unit);
        if (unit != null || action is ActionUnitAdd or ActionPermissionOpen)
        {
            // Tool events of an aid with no registered unit refresh no timer (TA1-23); PermissionRequest does.
            entry.LastSubTs = Math.Max(entry.LastSubTs, ev.Ts);
            entry.LastActivityTs = Math.Max(entry.LastActivityTs, ev.Ts);
        }

        if (unit != null)
        {
            unit.LastTs = Math.Max(unit.LastTs, ev.Ts);
        }

        switch (action)
        {
            case ActionUnitAdd:
                entry.LastSubStartTs = Math.Max(entry.LastSubStartTs, ev.Ts);
                entry.SeenStarts.Add(aid);
                if (unit == null)
                {
                    // A finished row keeps its number only while nobody else took it (R39); finished rows reserve nothing.
                    int done = entry.DoneUnits.FindIndex(d => d.Aid == aid);
                    int number = done >= 0 && entry.Units.Values.All(u => u.Number != entry.DoneUnits[done].Number)
                        ? entry.DoneUnits[done].Number
                        : NextUnitNumber(entry);
                    if (done >= 0)
                    {
                        entry.DoneUnits.RemoveAt(done);
                    }

                    unit = new Unit(aid, number, ev.Ts) { AgentType = ev.AgentType, Since = ev.Ts };
                    entry.Units[aid] = unit;
                    changes.Add(new SessionChange(ChangeKind.UnitAdded, entry.Sid, aid, ev.Ts, UnitState.Working));
                }

                break;
            case ActionUnitRemove:
                if (unit != null)
                {
                    entry.Units.Remove(aid);
                    entry.DoneUnits.Add((aid, unit.Number, unit.AgentType));
                    changes.Add(new SessionChange(ChangeKind.UnitRemoved, entry.Sid, aid, ev.Ts));
                    if (entry.Units.Count == 0 && entry.DeferredStopTs != null)
                    {
                        EnterHumming(entry, ev.Ts, ev.Ts, changes);
                    }
                }
                else if (!string.IsNullOrEmpty(ev.AgentType) && !entry.SeenStarts.Contains(aid))
                {
                    entry.Error = true;
                }

                break;
            case ActionPermissionOpen:
                if (unit != null)
                {
                    unit.Permissions.Add(ev.Tool);
                    SetUnit(entry, unit, UnitState.Permission, ev.Ts, changes);
                    changes.Add(new SessionChange(ChangeKind.FirstWait, entry.Sid, aid, ev.Ts));
                }

                break;
            case ActionPermissionClose:
                if (unit != null && unit.Permissions.Remove(ev.Tool)
                    && unit.State == UnitState.Permission && unit.Permissions.Count == 0)
                {
                    SetUnit(entry, unit, UnitState.Working, ev.Ts, changes);
                }

                break;
        }
    }

    // Transcript turn_end / interrupted followed by Notification(idle_prompt) -> humming (R1 auxiliary row, C5).
    private static void HandleIdleHint(Entry entry, long ts, List<SessionChange> changes)
    {
        if (entry.Main != UnitState.Working || entry.PendingTurnEndTs is not long turnEndTs || ts < turnEndTs)
        {
            return;
        }

        EnterHumming(entry, turnEndTs, ts, changes, completed: !entry.PendingTurnEndInterrupted);
    }

    // Turn end: clears the multiset and open asks, hum_base = turnEndTs, emits TurnEnd and moves to humming.
    // completed == false (StopFailure, interrupted turn): the turn bucket still settles but no TurnCompleted is emitted (R1).
    private static void EnterHumming(Entry entry, long turnEndTs, long stateTs, List<SessionChange> changes, bool completed = true)
    {
        bool wasWorking = entry.Main == UnitState.Working;
        entry.DeferredStopTs = null;
        entry.DoneUnits.Clear();
        entry.Permissions.Clear();
        entry.OpenTools.Clear();
        entry.OpenAsks.Clear();
        entry.PendingTurnEndTs = null;
        entry.HumBase = turnEndTs;
        changes.Add(new SessionChange(ChangeKind.TurnEnd, entry.Sid, null, turnEndTs));
        SetMain(entry, UnitState.Humming, stateTs, changes);
        if (completed && wasWorking)
        {
            changes.Add(new SessionChange(ChangeKind.TurnCompleted, entry.Sid, null, stateTs));
        }
    }

    // R45: Stop while sub-agents live (bg_subagents > 0 or a live unit) leaves the main working until the last one stops.
    private static void DeferStop(Entry entry, long ts, List<SessionChange> changes)
    {
        entry.Permissions.Clear();
        entry.OpenAsks.Clear();
        entry.OpenTools.Clear();
        entry.PendingTurnEndTs = null;
        entry.DeferredStopTs = ts;
        SetMain(entry, UnitState.Working, ts, changes);
    }

    // Main-unit activity. R19: humming/bored wakes only when ts > hum_base + G (ts comparison, not read order);
    // otherwise only the last event time (already updated by the caller) moves (K9).
    private void MainActivity(Entry entry, long ts, List<SessionChange> changes)
    {
        if (entry.Main is UnitState.Humming or UnitState.Bored)
        {
            if (ts > entry.HumBase + _graceMs)
            {
                entry.LastActivityTs = Math.Max(entry.LastActivityTs, ts);
                entry.PendingTurnEndTs = null;
                entry.Error = false;
                SetMain(entry, UnitState.Working, ts, changes);
            }

            return;
        }

        entry.LastActivityTs = Math.Max(entry.LastActivityTs, ts);
        DropDeferredStop(entry, ts);
        if (entry.PendingTurnEndTs is long pending && ts > pending)
        {
            entry.PendingTurnEndTs = null;
        }
    }

    // Main activity later than the deferred Stop + G means the turn went on (R45).
    private void DropDeferredStop(Entry entry, long ts)
    {
        if (entry.DeferredStopTs is long deferred && ts > deferred + _graceMs)
        {
            entry.DeferredStopTs = null;
        }
    }

    private Entry EnsureOpen(Entry? entry, string sid, long ts, List<SessionChange> changes)
    {
        entry ??= GetOrAdd(sid);
        if (!entry.IsOpen)
        {
            entry.Main = UnitState.Working;
            entry.MainSince = ts;
            entry.OpenTools.Clear();
            entry.DeferredStopTs = null;
            entry.DoneUnits.Clear();
            entry.SeenStarts.Clear();
            entry.Error = false;
            entry.SessionEndTs = null;
            entry.PendingExitAt = null;
            entry.ExitClosedTs = null;
            entry.LastActivityTs = ts;
            entry.LastEventTs = Math.Max(entry.LastEventTs, ts);
            entry.LastSubTs = long.MinValue;
            entry.HumBase = ts;
            entry.PendingTurnEndTs = null;
            entry.OpenAsks.Clear();
            entry.Permissions.Clear();
            entry.Units.Clear();
            entry.OpenOrder = ++_openCounter;
            changes.Add(new SessionChange(ChangeKind.Opened, sid, null, ts, UnitState.Working));
        }

        return entry;
    }

    // Applies thresholds due at now to one open session. Order inside the session follows Ts.
    private void Expire(Entry entry, long now, List<SessionChange> changes)
    {
        var local = new List<SessionChange>();
        if (entry.PendingExitAt is long vanished && now - vanished >= _graceMs)
        {
            ExitCause cause = entry.Main is UnitState.Working or UnitState.Asking or UnitState.Permission
                ? ExitCause.Unplugged
                : ExitCause.Normal;
            Close(entry, vanished, local, cause);
            changes.AddRange(local);
            return;
        }

        long lastRemoval = long.MinValue;
        foreach (Unit unit in entry.Units.Values.OrderBy(u => u.Number).ToList())
        {
            if (now - unit.LastTs >= _thresholdMs)
            {
                entry.Units.Remove(unit.Aid);
                lastRemoval = Math.Max(lastRemoval, unit.LastTs + _thresholdMs);
                local.Add(new SessionChange(ChangeKind.UnitRemoved, entry.Sid, unit.Aid, unit.LastTs + _thresholdMs));
            }
        }

        if (lastRemoval != long.MinValue && entry.Units.Count == 0 && entry.DeferredStopTs != null)
        {
            // The sub-agents timed out without a SubagentStop: the held Stop closes the turn at that time (R45 safety net).
            EnterHumming(entry, lastRemoval, lastRemoval, local);
        }

        switch (entry.Main)
        {
            case UnitState.Humming:
            case UnitState.Bored:
                long baseTs = Math.Max(entry.HumBase, entry.LastSubTs);
                if (entry.Main == UnitState.Humming && now - baseTs >= _hummingMs)
                {
                    SetMain(entry, UnitState.Bored, baseTs + _hummingMs, local);
                }

                if (now - baseTs >= _thresholdMs)
                {
                    Close(entry, baseTs + _thresholdMs, local);
                }

                break;
            case UnitState.Asking:
            case UnitState.Permission:
                if (now - entry.LastEventTs >= _thresholdMs)
                {
                    Close(entry, entry.LastEventTs + _thresholdMs, local);
                }

                break;
            case UnitState.Working:
                // Stagnant working (C1): no event for T and no working sub-agent.
                if (now - entry.LastActivityTs >= _thresholdMs && !entry.Units.Values.Any(u => u.State == UnitState.Working))
                {
                    Close(entry, entry.LastActivityTs + _thresholdMs, local);
                }

                break;
        }

        changes.AddRange(local.OrderBy(c => c.Ts));
    }

    private static void Close(Entry entry, long ts, List<SessionChange> changes, ExitCause? cause = null)
    {
        UnitState previous = entry.Main ?? UnitState.OffDuty;
        foreach (Unit unit in entry.Units.Values.OrderBy(u => u.Number))
        {
            changes.Add(new SessionChange(ChangeKind.UnitRemoved, entry.Sid, unit.Aid, ts));
        }

        entry.Units.Clear();
        entry.Permissions.Clear();
        entry.OpenTools.Clear();
        entry.OpenAsks.Clear();
        entry.DeferredStopTs = null;
        entry.DoneUnits.Clear();
        entry.Error = false;
        entry.SessionEndTs = null;
        entry.PendingExitAt = null;
        entry.ExitClosedTs = cause == null ? null : ts;
        entry.PendingTurnEndTs = null;
        entry.Main = UnitState.OffDuty;
        changes.Add(new SessionChange(ChangeKind.Closed, entry.Sid, null, ts, UnitState.OffDuty, previous, cause));
    }

    private static void SetMain(Entry entry, UnitState state, long ts, List<SessionChange> changes)
    {
        if (entry.Main == state)
        {
            return;
        }

        entry.Main = state;
        entry.MainSince = ts;
        changes.Add(new SessionChange(ChangeKind.State, entry.Sid, null, ts, state));
    }

    private static void SetUnit(Entry entry, Unit unit, UnitState state, long ts, List<SessionChange> changes)
    {
        if (unit.State == state)
        {
            return;
        }

        unit.State = state;
        unit.Since = ts;
        changes.Add(new SessionChange(ChangeKind.State, entry.Sid, unit.Aid, ts, state));
    }

    // Parse failures carry sid "" (I2) and ignored_session_ids are self-test records: neither becomes a session.
    private bool IsTracked(string sid) => sid.Length > 0 && !_ignoredSessionIds.Contains(sid);

    private Entry GetOrAdd(string sid)
    {
        if (!_sessions.TryGetValue(sid, out Entry? entry))
        {
            entry = new Entry(sid);
            _sessions[sid] = entry;
        }

        return entry;
    }

    private static void CaptureMeta(Entry entry, HookEvent ev)
    {
        if (ev.HostPid is int pid)
        {
            entry.HostPid = pid;
        }
    }

    private static void CaptureCwd(Entry entry, string? cwd)
    {
        // N22: the first observed cwd is fixed for the session.
        if (entry.Cwd == null && !string.IsNullOrEmpty(cwd))
        {
            entry.Cwd = cwd;
        }
    }

    private static int NextUnitNumber(Entry entry)
    {
        var used = new HashSet<int>(entry.Units.Values.Select(u => u.Number));
        int candidate = 2;
        while (used.Contains(candidate))
        {
            candidate++;
        }

        return candidate;
    }

    private static IReadOnlyList<SessionChange> Filter(List<SessionChange> changes, ApplyMode mode)
    {
        return mode switch
        {
            ApplyMode.Live => changes,
            ApplyMode.Catchup => changes.Where(c => c.Kind is ChangeKind.Opened or ChangeKind.Closed).ToList(),
            _ => Array.Empty<SessionChange>(),
        };
    }

    private static string? CurrentToolOf(List<(string Ref, string Name)> tools) => tools.Count == 0 ? null : tools[^1].Name;

    private static SessionView ToView(Entry entry)
    {
        UnitState main = entry.Main ?? UnitState.OffDuty;
        bool subWorking = entry.Units.Values.Any(u => u.State == UnitState.Working);
        UnitState displayed = main == UnitState.Humming && subWorking ? UnitState.Working : main;
        var units = new List<UnitStateView>
        {
            new(entry.Sid, null, 1, displayed, entry.LastEventTs, null, entry.MainSince, entry.Permissions.Latest, entry.Error,
                CurrentToolOf(entry.OpenTools)),
        };
        units.AddRange(entry.Units.Values
            .OrderBy(u => u.Number)
            .Select(u => new UnitStateView(entry.Sid, u.Aid, u.Number, u.State, u.LastTs, null, u.Since, u.Permissions.Latest,
                u.Error, CurrentToolOf(u.OpenTools), u.AgentType)));
        bool wait = displayed == UnitState.Working && entry.Units.Count > 0
            && (entry.DeferredStopTs != null || main == UnitState.Humming || entry.LastMainTs < entry.LastSubStartTs);
        return new SessionView(entry.Sid, entry.Cwd, main, entry.LastEventTs, units, entry.Headless, displayed,
            entry.HostPid, wait, entry.Error, entry.SessionTitle, entry.DoneUnits.Select(d => new DoneSubagentView(d.Aid, d.Number, d.AgentType)).ToList(), entry.FirstHookTs);
    }

    private sealed class Entry
    {
        public Entry(string sid)
        {
            Sid = sid;
        }

        public string Sid { get; }

        public string? Cwd { get; set; }

        public bool Headless { get; set; }

        // null = never opened ("(none)" row of R1).
        public UnitState? Main { get; set; }

        public bool IsOpen => Main is not null and not UnitState.OffDuty;

        public long LastEventTs { get; set; } = long.MinValue;

        public long LastActivityTs { get; set; }

        public long HumBase { get; set; }

        public long LastSubTs { get; set; } = long.MinValue;

        public long? PendingTurnEndTs { get; set; }

        public HashSet<string> OpenAsks { get; } = new(StringComparer.Ordinal);

        public PermissionSet Permissions { get; } = new();

        public List<(string Ref, string Name)> OpenTools { get; } = new();

        public Dictionary<string, Unit> Units { get; } = new(StringComparer.Ordinal);

        public long OpenOrder { get; set; }

        public long MainSince { get; set; }

        // R45: a Stop held back while sub-agents live; the turn closes when the last one stops.
        public long? DeferredStopTs { get; set; }

        // R39: finished sub-agent rows (aid, unit number), cleared when the turn closes or the session ends.
        public List<(string Aid, int Number, string? AgentType)> DoneUnits { get; } = new();

        public long LastMainTs { get; set; } = long.MinValue;

        public long LastSubStartTs { get; set; } = long.MinValue;

        public bool PendingTurnEndInterrupted { get; set; }

        // R44: shown as a badge/dot, never a state. Raised by StopFailure, parse faults and event-order contradictions.
        public bool Error { get; set; }

        // A SessionEnd closes the session at this ts; an older-ts event arriving later is an order contradiction (R44 b).
        public long? SessionEndTs { get; set; }

        // R42: the agent process vanished at this time; resolved once G has passed without a SessionEnd or a newer hook event.
        public long? PendingExitAt { get; set; }

        // Smallest ts of any hook event seen for this sid (replay included, selftest excluded): only such sessions may open (F1 5단계).
        public long? FirstHookTs { get; set; }

        // Set when the session closed because its process vanished: only activity newer than this reopens it (TA1-31).
        public long? ExitClosedTs { get; set; }

        public HashSet<string> SeenStarts { get; } = new(StringComparer.Ordinal);

        public int? HostPid { get; set; }

        public string? SessionTitle { get; set; }
    }

    private sealed class Unit
    {
        public Unit(string aid, int number, long ts)
        {
            Aid = aid;
            Number = number;
            LastTs = ts;
        }

        public string Aid { get; }

        public int Number { get; }

        public UnitState State { get; set; } = UnitState.Working;

        public long LastTs { get; set; }

        public PermissionSet Permissions { get; } = new();

        public List<(string Ref, string Name)> OpenTools { get; } = new();

        public string? AgentType { get; set; }

        public long Since { get; set; }

        public bool Error { get; set; }
    }

    // Per-unit PermissionRequest multiset (TA1-2) plus arrival order, so the newest still-open tool name can be shown.
    private sealed class PermissionSet
    {
        private readonly List<string> _open = new();

        public int Count => _open.Count;

        public string? Latest => _open.Count == 0 ? null : _open[^1];

        public void Add(string? tool) => _open.Add(tool ?? NoKey);

        public bool Remove(string? tool)
        {
            int index = _open.LastIndexOf(tool ?? NoKey);
            if (index < 0)
            {
                return false;
            }

            _open.RemoveAt(index);
            return true;
        }

        public void Clear() => _open.Clear();
    }
}
