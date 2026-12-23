using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using AgentView.Core.Game;
using AgentView.Core.Time;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.Ingest;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests.Tester;

/// <summary>
/// F18 app-off handling (TA18-*): the simulation stops while off, wall-clock things keep running, tokens written while off are
/// caught up once, with the exceptions for sessions that started and ended off, null character sessions and logs older than the
/// first run. The gate-closed interval (hook missing) follows the same rules.
/// </summary>
public sealed class F18_OffTests
{
    [Fact]
    public void SimulationIsFrozenWhileOff_AndWasMovingWhileRunning()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        long last = t0;
        for (int i = 1; i <= 30; i++)
        {
            last = t0 + (i * World.Min);
            app.Tick(last);
        }

        SaveCharacterState before = Snapshot(app.Save.Characters["hatsune_miku"]);
        long simBefore = app.Save.SimClockMs;
        Assert.True(simBefore > 0, "control: the running app advances the simulation clock");
        Assert.NotEqual(50, before.Mood);
        Assert.True(before.Affection > 0, "control: affection grows with simulation time");

        // Off for five hours, then back.
        long now = last + (5 * World.Hour);
        World second = G2Kit.SaveAndRestart(app, now);
        SaveCharacterState after = second.Save.Characters["hatsune_miku"];
        Assert.Equal(simBefore, second.Save.SimClockMs);
        Assert.Equal(before.Mood, after.Mood);
        Assert.Equal(before.Affection, after.Affection);
        Assert.Equal(before.GResetSimMs, after.GResetSimMs);

        // The first tick after the restart moves the simulation by that tick only, not by the off time.
        second.Tick(now + World.Sec);
        Assert.Equal(simBefore + World.Sec, second.Save.SimClockMs);
    }

    [Fact]
    public void TokensWrittenWhileOff_AreCreditedOnce_AcrossFurtherRestarts_AndDuplicatesAreIgnored()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendAssistant("s1", "m1", t0 + (2 * World.Sec), 20_000);
        app.Pump(t0 + (3 * World.Sec));
        Assert.Equal(2, app.Engine.Snapshot().Balance);

        home.AppendAssistant("s1", "m2", t0 + (10 * World.Min), 30_000);
        World second = G2Kit.SaveAndRestart(app, t0 + (20 * World.Min));
        Assert.Equal(3, second.LastReport!.CurrencyCredited);
        Assert.Equal(5, second.Engine.Snapshot().Balance);

        // Another restart without new log content: nothing is read or credited again.
        World third = G2Kit.SaveAndRestart(second, t0 + (30 * World.Min));
        Assert.Equal(0, third.LastReport!.CurrencyCredited);
        Assert.Equal(5, third.Engine.Snapshot().Balance);

        // The same message ids written again (log rewrite) are not credited a second time.
        home.AppendAssistant("s1", "m1", t0 + (2 * World.Sec), 20_000);
        home.AppendAssistant("s1", "m2", t0 + (10 * World.Min), 30_000);
        World fourth = G2Kit.SaveAndRestart(third, t0 + (40 * World.Min));
        Assert.Equal(0, fourth.LastReport!.CurrencyCredited);
        Assert.Equal(5, fourth.Engine.Snapshot().Balance);
        Assert.Equal(0, fourth.Save.Characters["hatsune_miku"].Xp);
    }

    [Fact]
    public void SessionStartedAndEndedWhileOff_CurrencyOnly_NoXpNoRegular_OneAbsenceSummary_NoSessionLines()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        long c = t0 + World.Min;
        home.AppendEvent("UserPromptSubmit", "s2", c);
        home.AppendAssistant("s2", "m1", c + World.Sec, 10_000);
        home.AppendEvent("SessionEnd", "s2", c + (2 * World.Sec));

        World second = G2Kit.SaveAndRestart(app, t0 + (10 * World.Min));

        CatchupReport report = second.LastReport!;
        Assert.Equal(1, report.CurrencyCredited);
        Assert.Equal(1, report.AbsenceSessionCount);
        Assert.Equal(1, second.Engine.Snapshot().Balance);
        Assert.Equal(0, second.Save.Characters["hatsune_miku"].Xp);
        Assert.Empty(second.Save.FolderRegulars);
        Assert.Equal(new[] { "join", "absence_summary" }, home.ChronicleTypes());
        JsonElement line = G2Kit.RawChronicle(home)[1];
        Assert.Equal(1, line.GetProperty("params").GetProperty("count").GetInt32());
        Assert.Equal(1, line.GetProperty("params").GetProperty("amount").GetInt64());
        Assert.Empty(second.Engine.Snapshot().Sessions);
    }

    [Fact]
    public void SessionOpenAtLaunch_OffTokensGiveCurrencyButNoXp_LaterMessagesGiveXp_OneSessionStartLine()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("PostToolUse", "s1", t0 + (2 * World.Sec), tool: "Bash");
        app.Pump(t0 + (3 * World.Sec));
        double xp0 = app.Save.Characters["hatsune_miku"].Xp;

        home.AppendAssistant("s1", "m1", t0 + (11 * World.Min), 30_000);
        long now = t0 + (20 * World.Min);
        World second = G2Kit.SaveAndRestart(app, now);
        Assert.Equal(3, second.LastReport!.CurrencyCredited);
        Assert.Equal(xp0, second.Save.Characters["hatsune_miku"].Xp);

        // A message after the assignment time earns xp once the turn settles.
        home.AppendEvent("PostToolUse", "s1", now + World.Sec, tool: "Bash");
        home.AppendAssistant("s1", "m2", now + (2 * World.Sec), 20_000);
        home.AppendEvent("Stop", "s1", now + (5 * World.Sec));
        second.Pump(now + (6 * World.Sec));
        second.Tick(now + (30 * World.Sec));

        Assert.True(second.Save.Characters["hatsune_miku"].Xp > xp0, "the message after the assignment earned no xp");
        Assert.Equal(1, home.ChronicleTypes().Count(t => t == "session_start"));
    }

    [Fact]
    public void NullCharacterSession_TokensWhileOff_AreNotCredited_RealSessionTokensAre()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("UserPromptSubmit", "s2", t0 + (2 * World.Sec));
        app.Pump(t0 + (3 * World.Sec));
        Assert.Single(app.Engine.Snapshot().Assignments, a => a.Sid == "s1" && a.CharId == "hatsune_miku");
        Assert.Single(app.Engine.Snapshot().Assignments, a => a.Sid == "s2" && a.CharId is null);
        Assert.Single(app.Save.NullSessions, n => n.Sid == "s2");

        home.AppendAssistant("s1", "m1", t0 + (10 * World.Min), 30_000);
        home.AppendAssistant("s2", "m2", t0 + (11 * World.Min), 50_000);
        World second = G2Kit.SaveAndRestart(app, t0 + (20 * World.Min));

        Assert.Equal(3, second.LastReport!.CurrencyCredited);
        Assert.Equal(3, second.Engine.Snapshot().Balance);
        Assert.Equal(0, second.Save.Characters["hatsune_miku"].Xp);
        Assert.Single(second.Save.NullSessions, n => n.Sid == "s2");
    }

    [Fact]
    public void HummingHourAndOffDutyThreshold_FollowTheWallClockOfTheStopStamp_AcrossOffTime()
    {
        long hummingMs;
        long thresholdMs;
        using (var probe = new Home())
        {
            TimingConfig timing = World.FirstRun(probe, probe.T0).Data.Timing;
            hummingMs = timing.HummingMin * World.Min;
            thresholdMs = timing.OffDutyThresholdMin * World.Min;
        }

        Assert.Equal(60 * World.Min, hummingMs);

        foreach ((long offset, UnitState? expected) in new (long, UnitState?)[]
                 {
                     (hummingMs - World.Sec, UnitState.Humming),
                     (hummingMs + World.Sec, UnitState.Bored),
                     (thresholdMs - World.Sec, UnitState.Bored),
                     (thresholdMs + World.Sec, null),
                 })
        {
            using var home = new Home();
            long t0 = home.T0;
            World app = G2Kit.Onboard(home, t0);
            home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
            long stop = t0 + (2 * World.Sec);
            home.AppendEvent("Stop", "s1", stop);
            app.Pump(t0 + (3 * World.Sec));

            World second = G2Kit.SaveAndRestart(app, stop + offset);

            BandModel model = second.Engine.Snapshot();
            if (expected is UnitState state)
            {
                Assert.Equal(state, World.Shown(Assert.Single(model.Sessions)));
                Assert.Equal(0, second.LastReport!.SessionsClosed);
            }
            else
            {
                Assert.Empty(model.Sessions);
                Assert.Equal(1, second.LastReport!.SessionsClosed);
                Assert.Contains(home.Chronicle(), l => l.Type == "session_end" && l.Ts == stop + thresholdMs);
            }
        }
    }

    [Fact]
    public void LogsFromBeforeTheFirstRun_AreNeverCaughtUp_NotNowNotAfterARestart()
    {
        using var home = new Home();
        long t0 = home.T0;
        long old = t0 - World.Hour;
        home.AppendEvent("UserPromptSubmit", "old", old);
        home.AppendAssistant("old", "m1", old + World.Sec, 50_000);
        home.AppendEvent("SessionEnd", "old", old + World.Min);

        World app = G2Kit.Onboard(home, t0);
        Assert.Equal(0, app.Engine.Snapshot().Balance);
        Assert.Equal(new[] { "join" }, home.ChronicleTypes());

        World second = G2Kit.SaveAndRestart(app, t0 + World.Hour);
        Assert.Equal(0, second.LastReport!.CurrencyCredited);
        Assert.Equal(0, second.Engine.Snapshot().Balance);
        Assert.Equal(0, second.Save.Characters["hatsune_miku"].Xp);
        Assert.Empty(second.Save.FolderRegulars);
        Assert.Equal(new[] { "join" }, home.ChronicleTypes());

        // Logs written after the first run do count.
        home.AppendEvent("UserPromptSubmit", "new", t0 + (2 * World.Hour) - World.Min);
        home.AppendAssistant("new", "m9", t0 + (2 * World.Hour) - 30_000, 10_000);
        World third = G2Kit.SaveAndRestart(second, t0 + (2 * World.Hour));
        Assert.Equal(1, third.LastReport!.CurrencyCredited);
    }

    [Fact]
    public void GateClosedInterval_OneAbsenceSummaryWithCountAndAmount_NullSessionExcluded_StateJudgedByWallClock()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("UserPromptSubmit", "sn", t0 + (2 * World.Sec));
        app.Pump(t0 + (3 * World.Sec));
        Assert.Single(app.Save.NullSessions, n => n.Sid == "sn");
        app.GateClosed(t0 + World.Min);
        app.Tick(t0 + (2 * World.Min));

        // While closed: s1 works and stops, the null session works, and s2 starts and ends inside the interval.
        long c = t0 + World.Min;
        home.AppendAssistant("s1", "m1", c + World.Min, 30_000);
        home.AppendEvent("Stop", "s1", c + (2 * World.Min));
        home.AppendAssistant("sn", "m2", c + (3 * World.Min), 50_000);
        home.AppendEvent("UserPromptSubmit", "s2", c + (4 * World.Min));
        home.AppendAssistant("s2", "m3", c + (5 * World.Min), 10_000);
        home.AppendEvent("SessionEnd", "s2", c + (6 * World.Min));
        long reopen = c + (10 * World.Min);
        CatchupReport report = app.GateReopened(reopen);

        Assert.Equal(4, report.CurrencyCredited);
        Assert.Equal(1, report.AbsenceSessionCount);
        Assert.Equal(0, app.Save.Characters["hatsune_miku"].Xp);
        Assert.Empty(app.Save.FolderRegulars);
        Assert.Equal(1, home.ChronicleTypes().Count(t => t == "absence_summary"));
        Assert.DoesNotContain(home.Chronicle(), l => l.Type == "session_end" && l.Ts == c + (6 * World.Min));
        JsonElement summary = G2Kit.RawChronicle(home).Single(e => e.GetProperty("type").GetString() == "absence_summary");
        Assert.Equal(1, summary.GetProperty("params").GetProperty("count").GetInt32());

        // The amount covers the sessions that started and ended inside the interval (s2: 10 000 tokens = 1 unit). The SPEC
        // wording "(session count, currency increase)" does not say whether the other sessions' tokens belong in it.
        Assert.Equal(1, summary.GetProperty("params").GetProperty("amount").GetInt64());

        // s1 stopped at c + 2 min and the reopen is eight minutes later: the state is re-judged from the last event and the wall
        // clock (humming), not from the time the gate was closed.
        Assert.Equal(UnitState.Humming, World.Shown(Assert.Single(app.Engine.Snapshot().Sessions, s => s.Sid == "s1")));
    }

    [Fact]
    public void GateReopenedAfterTheOffDutyThreshold_ClosesTheSessionAtStopPlusT()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        app.Pump(t0 + (2 * World.Sec));
        app.GateClosed(t0 + World.Min);
        long stop = t0 + (2 * World.Min);
        home.AppendEvent("Stop", "s1", stop);
        long threshold = app.Data.Timing.OffDutyThresholdMin * World.Min;

        CatchupReport report = app.GateReopened(stop + threshold + World.Sec);

        Assert.Equal(1, report.SessionsClosed);
        Assert.Empty(app.Engine.Snapshot().Sessions);
        Assert.Contains(home.Chronicle(), l => l.Type == "session_end" && l.Ts == stop + threshold);
    }

    [Fact]
    public void GateClosedInterval_WithoutASessionThatStartedAndEnded_RecordsNoAbsenceSummary_SpecWordingOpen()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        app.Pump(t0 + (2 * World.Sec));
        app.GateClosed(t0 + World.Min);
        home.AppendAssistant("s1", "m1", t0 + (2 * World.Min), 30_000);

        CatchupReport report = app.GateReopened(t0 + (10 * World.Min));

        // The SPEC sentence for the missing hook interval says one absence summary is recorded; the general rule says "when a
        // session started and ended while off". Current behaviour: tokens credited, no summary line. Reported as open.
        Assert.Equal(3, report.CurrencyCredited);
        Assert.Equal(0, report.AbsenceSessionCount);
        Assert.DoesNotContain("absence_summary", home.ChronicleTypes());
    }

    [Fact]
    public void GateClosedAtStartup_FirstGateReopenReplaysStateAndCatchesUp_ThenWorkerStartsWithNoCursorOnlyBatch()
    {
        using var home = new Home();
        long t0 = home.T0;
        World first = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("PostToolUse", "s1", t0 + (2 * World.Sec), tool: "Bash");
        first.Pump(t0 + (3 * World.Sec));
        Assert.True(first.Store.Save(first.Save));

        // The app starts with the hook gate closed: no Startup, no worker (App.StartRuntime else branch).
        home.AppendEvent("PostToolUse", "s1", t0 + (10 * World.Min), tool: "Bash");
        home.AppendAssistant("s1", "m1", t0 + (11 * World.Min), 30_000);
        long openedAt = t0 + (20 * World.Min);
        ClosedApp app = ClosedApp.Start(home, openedAt);
        Assert.Equal(0, app.Engine.Snapshot().Balance);
        Assert.Empty(app.Engine.Snapshot().Sessions);
        Assert.NotNull(app.Save.GateClosedAt);
        app.Tick(openedAt + (5 * World.Min));
        home.AppendEvent("Stop", "s1", t0 + (25 * World.Min));

        // First GateReopened: the state-only replay still runs (the tracker is empty) and the gap events are caught up.
        CatchupReport report = app.Engine.GateReopened(t0 + (30 * World.Min));
        // 3 lines before the saved cursor (self test, SessionStart, PostToolUse) in state mode + 2 after it (PostToolUse, Stop).
        Assert.Equal(5, report.EventsReplayed);
        Assert.Equal(3, report.CurrencyCredited);
        Assert.Null(app.Save.GateClosedAt);
        BandModel model = app.Engine.Snapshot();
        Assert.Equal(UnitState.Humming, World.Shown(Assert.Single(model.Sessions)));
        Assert.Equal(("s1", "hatsune_miku", 1), (model.Assignments[0].Sid, model.Assignments[0].CharId, model.Assignments[0].AssignSeq));
        Assert.Equal(1, home.ChronicleTypes().Count(t => t == "session_start"));

        // The worker is created only now: its "last sent" cursor is the one the catch-up left, so it sends nothing until
        // something changes, then delivers the change.
        var worker = new IngestWorker(app.Events, app.Transcripts, new SystemClock(), app.Data.Timing);
        worker.Start();
        try
        {
            Assert.False(Arrives(worker, TimeSpan.FromSeconds(5)), "the new worker sent a batch although nothing changed");
            home.AppendEvent("PostToolUse", "s1", t0 + (31 * World.Min), tool: "Bash");
            Assert.True(Arrives(worker, World.WorkerTimeout));
            Assert.True(worker.Reader.TryRead(out IngestBatch? batch));
            app.Engine.Ingest(batch!);
            Assert.Equal(UnitState.Working, World.Shown(Assert.Single(app.Engine.Snapshot().Sessions)));
        }
        finally
        {
            worker.Stop();
        }
    }

    private static SaveCharacterState Snapshot(SaveCharacterState s) =>
        new() { Mood = s.Mood, Affection = s.Affection, GResetSimMs = s.GResetSimMs, Xp = s.Xp };

    private static bool Arrives(IngestWorker worker, TimeSpan window)
    {
        using var cts = new CancellationTokenSource(window);
        try
        {
            return worker.Reader.WaitToReadAsync(cts.Token).AsTask().GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    // An app start over an existing save whose hook gate is closed: the same wiring as World.Restart but without Startup.
    private sealed class ClosedApp
    {
        private readonly FakeClock _clock;
        private readonly long _origin;

        private ClosedApp(Engine engine, SaveModel save, EventReader events, TranscriptScanner transcripts, GameData data, FakeClock clock)
        {
            Engine = engine;
            Save = save;
            Events = events;
            Transcripts = transcripts;
            Data = data;
            _clock = clock;
            _origin = clock.Wall;
        }

        public Engine Engine { get; }

        public SaveModel Save { get; }

        public EventReader Events { get; }

        public TranscriptScanner Transcripts { get; }

        public GameData Data { get; }

        public static ClosedApp Start(Home home, long now)
        {
            (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(home.Paths.DataOverrideDir);
            Assert.Empty(issues);
            var clock = new FakeClock(now, 0);
            var store = new SaveStore(clock, new FileMover());
            SaveModel save = store.Load(home.Paths).Save!;
            var probe = new FileProbe();
            var events = new EventReader(home.Paths.EventsDir, save.Ingest.EventCursor ?? new EventCursor(null, 0, null, null), probe);
            var seen = new SeenIds(save.Ingest.SeenIds, save.FirstRunMs, save.Ingest.LastIngestMs, data.Timing.Ingest.DedupeWindowDays);
            var transcripts = new TranscriptScanner(home.Paths.ProjectsDir, save.Ingest.TranscriptCursors, seen, probe,
                                                    data.Economy.Conversion.Weights);
            var scheduler = new SaveScheduler(() => store.Save(save), clock, 10_000, 60_000);
            var engine = new Engine(data, save, home.Paths, events, transcripts, scheduler, new Random(1));
            engine.GateClosed(now);
            var app = new ClosedApp(engine, save, events, transcripts, data, clock);
            app.Tick(now);
            return app;
        }

        public void Tick(long wallMs)
        {
            _clock.Wall = wallMs;
            _clock.Mono = wallMs - _origin;
            Engine.Tick(wallMs, _clock.Mono);
        }
    }
}
