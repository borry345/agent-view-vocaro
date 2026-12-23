using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Assign;
using AgentView.Core.Catchup;
using AgentView.Core.Contracts;
using AgentView.Core.Game;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>F18 catch-up (TA18-x, TA6-3, TA1-8, TA2-8, TA3-8, TA3-10) on a GameState built like Engine builds it.</summary>
public sealed class CatchupRunnerTests : IDisposable
{
    private const string DirA = @"C:\work\alpha";
    private const long Unit = 10_000; // economy.conversion.tokens_per_unit (default data)
    private static readonly Lazy<GameData> DefaultData = new(() => GameDataLoader.Load(string.Empty).Data);
    private static readonly EventCursor SavedCursor = new("events-saved.jsonl", 100, null, null);
    private static readonly EventCursor AfterCursor = new("events-after.jsonl", 200, null, null);

    private readonly TempDirectory _dir = new();
    private readonly List<string> _calls = new();
    private readonly SaveModel _save;
    private readonly FakeEvents _events;
    private readonly FakeTranscripts _transcripts = new();
    private readonly FakeFlusher _flusher;
    private GameState? _state;

    public CatchupRunnerTests()
    {
        _save = new SaveModel { FirstRunMs = T0 - Hour, LastGameDay = 1, Onboarded = true };
        _save.Ingest.EventCursor = SavedCursor;
        AddMember("hatsune_miku", 1);
        _events = new FakeEvents(_calls);
        _flusher = new FakeFlusher(_calls);
    }

    private GameState State => _state ??= Build();

    private string ChroniclePath => _dir.Combine("chronicle.jsonl");

    public void Dispose() => _dir.Dispose();

    // ---- TA18-1, TA6-3 ----

    [Fact]
    public void SessionEndIsBasePlusT_AfterUpgradeDone_InTimeOrder_TA18_1_TA6_3()
    {
        Link("s1", "hatsune_miku", seq: 1, startRecorded: true);
        _save.Dorm.Upgrade = new DormUpgrade(2, T0, 2 * Hour);
        _events.Before.Add(Ev("PreToolUse", "s1", T0 - Hour, cwd: DirA));
        _events.Before.Add(Ev("Stop", "s1", T0));

        CatchupReport report = Run(T0 + 5 * Hour);

        List<JsonElement> lines = Lines();
        Assert.Equal(new[] { "dorm_upgrade", "session_end" }, lines.Select(TypeOf));
        Assert.Equal(T0 + 2 * Hour, lines[0].GetProperty("ts").GetInt64());
        Assert.Equal(State.Chronicle.DayOf(T0 + 2 * Hour), lines[0].GetProperty("day").GetInt64());
        Assert.Equal(T0 + T, lines[1].GetProperty("ts").GetInt64());
        Assert.Equal(2, _save.Dorm.Grade);
        Assert.Equal("hatsune_miku", _save.FolderRegulars[FolderKeys.CwdKey(DirA)]);
        Assert.Empty(State.Assignments);
        Assert.Equal(1, report.SessionsClosed);
        Assert.Equal(0, report.AbsenceSessionCount);
    }

    // ---- TA18-2 ----

    [Fact]
    public void ClosedThenNewActivityInGap_ReopensWithNewAssignSeq_TA18_2()
    {
        Link("s1", "hatsune_miku", seq: 1, startRecorded: true);
        _events.Before.Add(Ev("Stop", "s1", T0, cwd: DirA));
        _events.After.Add(Ev("PreToolUse", "s1", T0 + 4 * Hour));
        long now = T0 + 4 * Hour + Min;

        Run(now);

        Assignment reopened = State.Assignments["s1"];
        Assert.Equal(new Assignment("s1", "hatsune_miku", now, 2, now), reopened);
        Assert.Equal(new[] { "session_end", "session_start" }, Lines().Select(TypeOf));
        Assert.Equal(new[] { T0 + T, now }, Lines().Select(l => l.GetProperty("ts").GetInt64()));
        Assert.True(_save.SessionLinks["s1"].StartRecorded);
    }

    // ---- TA18-3: prune only after FlushNow, with the applied cursor ----

    [Fact]
    public void Prune_RunsAfterFlushNow_WithAppliedCursor_TA18_3()
    {
        _events.After.Add(Ev("PreToolUse", "s1", T0));
        _transcripts.Export = new TranscriptState(new Dictionary<string, FileCursor> { ["s1"] = new(10, 10, 5) },
                                                  new Dictionary<string, SeenIdEntry> { ["m1"] = new(3, T0) }, T0 + 7);

        Run(T0 + Min);

        Assert.Equal(new[] { "ReplayAll", "Poll", "FlushNow", "Prune" }, _calls);
        Assert.Equal(AfterCursor, _events.PrunedWith);
        Assert.Equal(DefaultData.Value.Timing.Ingest.EventRetentionDays, _events.PrunedRetention);
        Assert.Equal(AfterCursor, _save.Ingest.EventCursor);
        Assert.Equal(T0 + 7, _save.Ingest.LastIngestMs);
        Assert.Equal(10, _save.Ingest.TranscriptCursors["s1"].Offset);
        Assert.Equal(3, _save.Ingest.SeenIds["m1"].Total);
    }

    // ---- TA18-4 (part): gate reopen keeps the live state, credits currency only, one absence_summary ----

    [Fact]
    public void GateReopen_SkipsStateReplay_CreditsNoXp_AbsenceSummaryOnce_TA18_4()
    {
        _events.Before.Add(Ev("PreToolUse", "s1", T0 - Min, cwd: DirA));
        Run(T0);
        Assert.Equal("hatsune_miku", State.Assignments["s1"].CharId);
        double xpBefore = _save.Characters["hatsune_miku"].Xp;

        // Gate closed for a while: a session g1 starts and ends, s1 keeps working; then the gate reopens.
        _events.After.Add(Ev("PreToolUse", "g1", T0 + Hour));
        _events.After.Add(Ev("SessionEnd", "g1", T0 + 2 * Hour));
        _events.After.Add(Ev("PreToolUse", "s1", T0 + 2 * Hour));
        _transcripts.Deltas.Add(new TokenDelta("g1", null, "m1", T0 + Hour + 1, 3 * Unit));
        _transcripts.Deltas.Add(new TokenDelta("s1", null, "m2", T0 + 2 * Hour, 2 * Unit));
        CatchupReport report = Run(T0 + 3 * Hour);

        Assert.Equal(1, _calls.Count(c => c == "ReplayAll"));
        Assert.Equal(5, report.CurrencyCredited);
        Assert.Equal(5, _save.Economy.Balance);
        Assert.Equal(xpBefore, _save.Characters["hatsune_miku"].Xp);
        JsonElement absence = Assert.Single(Lines(), l => TypeOf(l) == "absence_summary");
        Assert.Equal(T0 + 2 * Hour, absence.GetProperty("ts").GetInt64());
        Assert.Equal(1, report.AbsenceSessionCount);
        Assert.Equal(new Assignment("s1", "hatsune_miku", T0, 1, T0 + 3 * Hour), State.Assignments["s1"]);
        Assert.False(State.Assignments.ContainsKey("g1"));
    }

    // ---- TA18-6: transcript-only session, stagnant close at a + T ----

    [Fact]
    public void TranscriptOnlySessionInGap_ClosesAtActivityPlusT_TA18_6()
    {
        long a = T0 + 20 * Min;
        _events.Before.Add(Ev("SessionStart", "c7", T0 - 1));
        _transcripts.Signals.Add(new TranscriptSignal("c7", null, T0, SignalKind.Activity, null));
        _transcripts.Signals.Add(new TranscriptSignal("c7", null, a, SignalKind.Activity, null));

        CatchupReport report = Run(T0 + 9 * Hour);

        JsonElement absence = Assert.Single(Lines());
        Assert.Equal("absence_summary", TypeOf(absence));
        Assert.Equal(a + T, absence.GetProperty("ts").GetInt64());
        Assert.Equal(2, report.SignalsReplayed);
    }

    // ---- TA1-8 / TA3-8: events before the cursor have no side effects ----

    [Fact]
    public void EventsBeforeCursor_StateOnly_NoChronicleRegularsOrCurrency_TA1_8_TA3_8()
    {
        _events.Before.Add(Ev("PreToolUse", "old", T0 - 5 * Hour, cwd: DirA));
        _events.Before.Add(Ev("SessionEnd", "old", T0 - 4 * Hour));
        _events.Before.Add(Ev("PermissionRequest", "gone", T0 - 6 * Hour, tool: "Bash", cwd: DirA));

        CatchupReport report = Run(T0);

        Assert.Empty(Lines());
        Assert.Empty(_save.FolderRegulars);
        Assert.Empty(State.Assignments);
        Assert.Equal(1, report.SessionsClosed); // "gone" (unassigned, pre-baseline) expires at T0 - 3h: counted, no side effect
        Assert.Equal(3, report.EventsReplayed);
    }

    [Fact]
    public void OpenAtCursorWithoutLink_StartupInflight_SessionStartNow()
    {
        _events.Before.Add(Ev("PreToolUse", "s1", T0 - Min, cwd: DirA));

        Run(T0);

        Assert.Equal(new Assignment("s1", "hatsune_miku", T0, 1, T0), State.Assignments["s1"]);
        JsonElement start = Assert.Single(Lines());
        Assert.Equal("session_start", TypeOf(start));
        Assert.Equal(T0, start.GetProperty("ts").GetInt64());
        Assert.False(State.Assigner.IsReal("s1", T0 - 1));
    }

    // ---- TA2-8: resumed keeps character and assign_seq, no second session_start, cut = now ----

    [Fact]
    public void ResumedSession_KeepsCharAndSeq_NoSecondStart_CutAtNow_TA2_8()
    {
        AddMember("kagamine_rin", 2);
        _save.Favorites.Add(new Favorite("hatsune_miku", 5));
        Link("s1", "kagamine_rin", seq: 3, startRecorded: true);
        _events.Before.Add(Ev("PreToolUse", "s1", T0 - 10 * Min, cwd: DirA));
        _events.After.Add(Ev("PreToolUse", "other", T0 - 5 * Min));

        Run(T0);

        Assert.Equal(new Assignment("s1", "kagamine_rin", T0 - Hour, 3, T0), State.Assignments["s1"]);
        Assert.Equal("hatsune_miku", State.Assignments["other"].CharId);
        Assert.Equal(T0, _save.SessionLinks["s1"].CutAt);
        Assert.True(_save.SessionLinks["s1"].StartRecorded);
        Assert.Equal(new[] { "session_start" }, Lines().Select(TypeOf));
        Assert.False(State.Assigner.IsReal("s1", T0 - 1));
        Assert.True(State.Assigner.IsReal("s1", T0));
    }

    // ---- TA3-10 and null sessions ----

    [Fact]
    public void LongGapDeltas_AllCredited_SavedNullSessionExcluded_TA3_10()
    {
        _save.NullSessions.Add(new NullSession("n1", DirA, T0 - Hour));
        _events.Before.Add(Ev("PreToolUse", "n1", T0 - Hour, cwd: DirA));
        _events.Before.Add(Ev("PreToolUse", "s1", T0 - Hour));
        for (int day = 1; day <= 9; day++)
        {
            _transcripts.Deltas.Add(new TokenDelta("s1", null, "m" + day, T0 + day * 24 * Hour, Unit));
            _transcripts.Deltas.Add(new TokenDelta("n1", null, "n" + day, T0 + day * 24 * Hour, Unit));
        }

        CatchupReport report = Run(T0 + 10 * 24 * Hour);

        Assert.Equal(9, report.CurrencyCredited);
        Assert.Equal(9, _save.Economy.Balance);
    }

    [Fact]
    public void SavedNullSessionEndingInGap_LeavesNullSessions_NoChronicle()
    {
        _save.NullSessions.Add(new NullSession("n1", DirA, T0 - Hour));
        _events.Before.Add(Ev("PreToolUse", "n1", T0 - Hour, cwd: DirA));
        _events.After.Add(Ev("SessionEnd", "n1", T0));

        CatchupReport report = Run(T0 + Min);

        Assert.Empty(_save.NullSessions);
        Assert.Empty(Lines());
        Assert.Equal(1, report.SessionsClosed);
        Assert.Equal(0, report.AbsenceSessionCount);
    }

    [Fact]
    public void Report_CountsEventsOfBothPhases_AndSignals()
    {
        _events.Before.Add(Ev("PreToolUse", "s1", T0 - Min));
        _events.After.Add(Ev("PostToolUse", "s1", T0, tool: "Read"));
        _transcripts.Signals.Add(new TranscriptSignal("s1", null, T0 + 1, SignalKind.Activity, null));

        CatchupReport report = Run(T0 + Min);

        Assert.Equal(new CatchupReport(2, 1, 0, 0, 0), report);
    }

    // ---- helpers ----

    private CatchupReport Run(long now)
    {
        _ = State;
        CatchupReport report = CatchupRunner.Run(State, _events, _transcripts, _flusher, now);
        _events.After.Clear();
        _transcripts.Deltas.Clear();
        _transcripts.Signals.Clear();
        return report;
    }

    private GameState Build()
    {
        GameData data = DefaultData.Value;
        var roster = new Roster(data, _save);
        var economy = new Economy(data, _save, roster, new Random(1));
        var characters = new CharacterSim(data, _save);
        var chronicle = new Chronicle(data, _save, ChroniclePath);
        var sessions = new SessionTracker(data.HookMapping, data.Timing);
        var assigner = new Assigner(roster.Assignable(), _save.Favorites, _save.FolderRegulars);
        return new GameState(_save, data, sessions, assigner, economy, roster, characters, chronicle);
    }

    private void AddMember(string id, int seq)
    {
        _save.Roster.Add(new SaveRosterMember { CharId = id, JoinSeq = seq, JoinedAt = T0 - Hour, SkinId = "default" });
        _save.Characters[id] = new SaveCharacterState { Mood = 50, Affection = 0, GResetSimMs = 0, Xp = 0 };
    }

    private void Link(string sid, string charId, int seq, bool startRecorded) =>
        _save.SessionLinks[sid] = new SessionLink(charId, seq, T0 - Hour, null, startRecorded, false, FolderKeys.CwdKey(DirA));

    private List<JsonElement> Lines()
    {
        if (!File.Exists(ChroniclePath))
        {
            return new List<JsonElement>();
        }

        return File.ReadAllLines(ChroniclePath)
            .Where(l => l.Length > 0)
            .Select(l => JsonDocument.Parse(l).RootElement.Clone())
            .ToList();
    }

    private static string TypeOf(JsonElement line) => line.GetProperty("type").GetString()!;

    private sealed class FakeEvents : IEventSource
    {
        private readonly List<string> _calls;

        public FakeEvents(List<string> calls)
        {
            _calls = calls;
        }

        public List<HookEvent> Before { get; } = new();

        public List<HookEvent> After { get; } = new();

        public EventCursor Cursor { get; private set; } = SavedCursor;

        public EventCursor? PrunedWith { get; private set; }

        public int PrunedRetention { get; private set; }

        public IEnumerable<HookEvent> ReplayAll(EventCursor until)
        {
            _calls.Add("ReplayAll");
            Assert.Equal(SavedCursor, until);
            return Before.ToList();
        }

        public IReadOnlyList<HookEvent> Poll()
        {
            _calls.Add("Poll");
            Cursor = AfterCursor;
            return After.ToList();
        }

        public int Prune(long nowMs, int retentionDays, EventCursor savedCursor)
        {
            _calls.Add("Prune");
            PrunedWith = savedCursor;
            PrunedRetention = retentionDays;
            return 0;
        }
    }

    private sealed class FakeTranscripts : ITranscriptSource
    {
        public List<TokenDelta> Deltas { get; } = new();

        public List<TranscriptSignal> Signals { get; } = new();

        public TranscriptState Export { get; set; } =
            new(new Dictionary<string, FileCursor>(), new Dictionary<string, SeenIdEntry>(), 0);

        public ScanBatch Poll(long nowMs, bool fullWalk)
        {
            Assert.True(fullWalk);
            return new ScanBatch(Deltas.ToList(), Signals.ToList(), new Dictionary<string, string>(), new Dictionary<string, bool>());
        }

        public TranscriptState ExportState() => Export;
    }

    private sealed class FakeFlusher : ISaveFlusher
    {
        private readonly List<string> _calls;

        public FakeFlusher(List<string> calls)
        {
            _calls = calls;
        }

        public void MarkDirty(long now) => _calls.Add("MarkDirty");

        public void FlushNow() => _calls.Add("FlushNow");
    }
}
