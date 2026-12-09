using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Ingest.Tests.Tester;

/// <summary>
/// G1 tester, F1 on the ingest side: the worker after the team-lead change (worker created after Startup, so the first batch
/// never carries only a cursor), no empty batches (baseline 2), detection latency of a new transcript, headless detection
/// (baseline 6), and the worker output driving SessionTracker end to end for "?" and automation sessions.
/// </summary>
public sealed class F1_WorkerAndDetectionTests
{
    private const string Projects = @"C:\fake\home\.claude\projects";
    private const string Events = @"C:\fake\local\agentview\events";
    private const string EventFile = @"C:\fake\local\agentview\events\events-2026-11-09.jsonl";
    private static readonly long T0 = TestSupport.Day0Ms;

    private static string EventLine(long ts, string sid, string ev = "PostToolUse", string? aid = null, string? cwd = null) =>
        "{\"v\":1,\"ts\":" + ts + ",\"ev\":\"" + ev + "\",\"sid\":\"" + sid + "\",\"aid\":" + (aid is null ? "null" : "\"" + aid + "\"") +
        ",\"tool\":\"Bash\",\"cwd\":" + (cwd is null ? "null" : "\"" + cwd + "\"") + ",\"pm\":null,\"kind\":null}\n";

    private static TranscriptScanner NewScanner(FakeFileProbe fs, IDictionary<string, FileCursor>? cursors = null,
                                                IReadOnlyDictionary<string, SeenIdEntry>? seen = null, long firstRun = 0) =>
        new(Projects, cursors ?? new Dictionary<string, FileCursor>(),
            new SeenIds(seen ?? new Dictionary<string, SeenIdEntry>(), firstRun, 0, 7), fs);

    private static IngestWorker NewWorker(EventReader reader, TranscriptScanner scanner, FakeClock clock) =>
        new(reader, scanner, clock, TestSupport.Timing());

    private static List<IngestBatch> Drain(IngestWorker worker)
    {
        var batches = new List<IngestBatch>();
        while (worker.Reader.TryRead(out IngestBatch? batch))
        {
            batches.Add(batch);
        }

        return batches;
    }

    private static bool CursorOnly(IngestBatch b) =>
        b.Events.Count == 0 && b.Scan.Deltas.Count == 0 && b.Scan.Signals.Count == 0 && b.Scan.CwdSeen.Count == 0
        && b.Scan.Headless.Count == 0 && b.TranscriptAfter is null && b.EventCursorAfter is not null;

    // ---- worker creation after Startup: no "cursor only" first batch, no empty batches ----

    [Fact]
    public void FreshWorkerOnEmptyDisk_SendsNoBatchAtAll_OverManyPollPeriods()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);

        for (int i = 0; i < 90; i++)
        {
            Assert.False(worker.PollOnce(), "poll " + i);
            clock.Advance(1000);
        }

        Assert.Empty(Drain(worker));
    }

    [Fact]
    public void WorkerOverBaselinedExistingFiles_FirstPollsSendNoBatch_ThenOnlyTheNewEventArrives()
    {
        var fs = new FakeFileProbe();
        string transcript = Path.Combine(Projects, "C--w", "old.jsonl");
        fs.Write(EventFile, EventLine(T0 + 1, "old") + EventLine(T0 + 2, "old", "Stop"));
        fs.Write(transcript, TestSupport.Lines(TestSupport.User("old", T0 + 1), TestSupport.Assistant("old", "m0", T0 + 2, 5, 5)));

        // What Startup leaves behind (onboarding baseline): cursors at the end of everything that exists.
        var seeker = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        EventCursor eventCursor = seeker.SeekEnd();
        IReadOnlyDictionary<string, FileCursor> baseline = NewScanner(fs, firstRun: T0).BaselineAll();

        var clock = new FakeClock(T0 + 10_000, 0);
        var reader = new EventReader(Events, eventCursor, fs);
        TranscriptScanner scanner = NewScanner(fs, baseline.ToDictionary(p => p.Key, p => p.Value), firstRun: T0);
        IngestWorker worker = NewWorker(reader, scanner, clock);

        for (int i = 0; i < 40; i++)
        {
            Assert.False(worker.PollOnce(), "poll " + i + " must not produce a batch (no cursor-only first batch)");
            clock.Advance(1000);
        }

        fs.Append(EventFile, EventLine(T0 + 20_000, "old", "PreToolUse"));
        clock.Advance(2000);
        Assert.True(worker.PollOnce());
        IngestBatch batch = Assert.Single(Drain(worker));
        Assert.Equal("PreToolUse", Assert.Single(batch.Events).Ev);
        Assert.False(CursorOnly(batch));
        Assert.NotNull(batch.EventCursorAfter);
    }

    [Fact]
    public void WorkerOverCursorSavedFromAnEarlierBatch_FirstPollsSendNoBatch()
    {
        var fs = new FakeFileProbe();
        fs.Write(EventFile, EventLine(T0 + 1, "s1") + EventLine(T0 + 2, "s1", "Stop"));
        var clock = new FakeClock(T0 + 5000, 0);
        var firstReader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker first = NewWorker(firstReader, NewScanner(fs), clock);
        Assert.True(first.PollOnce());
        IngestBatch saved = Assert.Single(Drain(first));
        Assert.NotNull(saved.EventCursorAfter);

        // A restart: a new worker over the cursor the previous worker handed out in its batch.
        var secondReader = new EventReader(Events, saved.EventCursorAfter!, fs);
        IngestWorker second = NewWorker(secondReader, NewScanner(fs, saved.TranscriptAfter?.Cursors.ToDictionary(p => p.Key, p => p.Value)), clock);
        for (int i = 0; i < 20; i++)
        {
            clock.Advance(1000);
            Assert.False(second.PollOnce(), "poll " + i);
        }
    }

    [Fact]
    public void MixedTimeline_NoBatchIsEverCursorOnly_AndNoBatchIsEmpty()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);
        var all = new List<IngestBatch>();

        for (int i = 0; i < 60; i++)
        {
            if (i == 5)
            {
                fs.Write(EventFile, EventLine(T0 + 5000, "s1", "UserPromptSubmit"));
            }

            if (i == 12)
            {
                fs.Write(Path.Combine(Projects, "C--w", "s1.jsonl"), TestSupport.Lines(TestSupport.Assistant("s1", "m1", T0 + 12_000, 1, 1)));
            }

            if (i == 30)
            {
                fs.Append(EventFile, EventLine(T0 + 30_000, "s1", "Stop"));
            }

            worker.PollOnce();
            all.AddRange(Drain(worker));
            clock.Advance(1000);
        }

        Assert.NotEmpty(all);
        Assert.DoesNotContain(all, CursorOnly);
        Assert.DoesNotContain(all, b => b.Events.Count == 0 && b.Scan.Deltas.Count == 0 && b.Scan.Signals.Count == 0
                                         && b.Scan.CwdSeen.Count == 0 && b.Scan.Headless.Count == 0
                                         && b.TranscriptAfter is null && b.EventCursorAfter is null);
    }

    [Fact]
    public void AfterTheLastContentBatch_QuietPollsSendNothing_SoNoLaterBatchCarriesAPollStart_Baseline2()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        fs.Write(EventFile, EventLine(T0 + 1, "s1", "Stop"));
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);
        Assert.True(worker.PollOnce());
        Drain(worker);

        // Two minutes of quiet: the worker stays silent, so the engine's turn close cannot rely on a later batch (it uses Tick).
        for (int i = 0; i < 120; i++)
        {
            clock.Advance(1000);
            Assert.False(worker.PollOnce());
        }

        Assert.Empty(Drain(worker));
    }

    // ---- detection latency (SPEC F1: detected within the detection period) ----

    [Fact]
    public void NewTranscriptWithoutAnyHookEvent_IsDetectedWithinOnePollPeriod_AsWorkingActivity()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);
        worker.PollOnce();
        Drain(worker);

        fs.Write(Path.Combine(Projects, "C--fresh", "new-sid.jsonl"),
            TestSupport.Lines(TestSupport.User("new-sid", T0 + 100, cwd: "C:/fresh")));

        long detectedAfter = -1;
        for (int ms = 500; ms <= 6000 && detectedAfter < 0; ms += 500)
        {
            clock.Advance(500);
            worker.PollOnce();
            if (Drain(worker).SelectMany(b => b.Scan.Signals).Any(s => s.Sid == "new-sid" && s.Kind == SignalKind.Activity))
            {
                detectedAfter = ms;
            }
        }

        // timing.poll.transcripts_sec and dir_mtime_sec are 3 s in TestSupport.Timing(); one period must be enough.
        Assert.True(detectedAfter > 0, "never detected");
        Assert.True(detectedAfter <= 3000, "detected after " + detectedAfter + " ms");
    }

    // ---- headless flag from the transcript entrypoint (baseline 6, guess until M3) ----

    [Theory]
    [InlineData("cli", false)]
    [InlineData("sdk-cli", true)]
    [InlineData("sdk-ts", true)]
    [InlineData("CLI", true)]
    public void Headless_IsEntrypointDifferentFromCli_CaseSensitive(string entrypoint, bool headless)
    {
        var fs = new FakeFileProbe();
        fs.Write(Path.Combine(Projects, "C--w", "h.jsonl"), TestSupport.Lines(TestSupport.User("h", T0 + 1, entrypoint: entrypoint)));

        ScanBatch batch = NewScanner(fs).Poll(T0 + 10, fullWalk: true);

        Assert.Equal(headless, batch.Headless["h"]);
    }

    [Fact]
    public void Headless_NoEntrypointKey_ReportsNothing_AndLastRecordWins()
    {
        var fs = new FakeFileProbe();
        string path = Path.Combine(Projects, "C--w", "h.jsonl");
        fs.Write(path, TestSupport.Lines(TestSupport.User("h", T0 + 1, entrypoint: null)));
        TranscriptScanner scanner = NewScanner(fs);

        Assert.DoesNotContain("h", scanner.Poll(T0 + 10, fullWalk: true).Headless.Keys);

        fs.Append(path, TestSupport.Lines(TestSupport.User("h", T0 + 2, entrypoint: "sdk-cli"), TestSupport.User("h", T0 + 3, entrypoint: "cli")));
        Assert.False(scanner.Poll(T0 + 20, fullWalk: true).Headless["h"]);
    }

    [Fact]
    public void Headless_SubagentFileRecords_AreReportedForTheParentSid()
    {
        var fs = new FakeFileProbe();
        string sub = Path.Combine(Projects, "C--w", "p", "subagents", "agent-a1.jsonl");
        fs.Write(Path.Combine(Projects, "C--w", "p.jsonl"), TestSupport.Lines(TestSupport.User("p", T0 + 1)));
        fs.Write(sub, TestSupport.Lines(TestSupport.Assistant("p", "ms", T0 + 2, 1, 1, entrypoint: "sdk-cli", agentId: "a1")));

        ScanBatch batch = NewScanner(fs).Poll(T0 + 10, fullWalk: true);

        Assert.True(batch.Headless["p"]);
        Assert.DoesNotContain("a1", batch.Headless.Keys);
    }

    // ---- worker output drives the tracker (F1 "?" criterion, automation sessions) ----

    private static SessionTracker NewTracker() => new(
        new HookMappingConfig(1, new[]
        {
            new HookRule("PermissionRequest", null, "permission_open"),
            new HookRule("PostToolUse", null, "permission_close"),
            new HookRule("Stop", null, "turn_end"),
            new HookRule("SessionEnd", null, "session_end"),
            new HookRule("Notification", "idle_prompt", "idle_hint"),
        }, false, new[] { "selftest" }),
        TestSupport.Timing());

    private static void Feed(SessionTracker tracker, IngestBatch batch)
    {
        foreach (HookEvent ev in batch.Events.OrderBy(e => e.Ts))
        {
            tracker.ApplyEvent(ev, ApplyMode.Live);
        }

        tracker.ObserveScan(batch.Scan.CwdSeen, batch.Scan.Headless);
        tracker.ApplySignals(batch.Scan.Signals.OrderBy(s => s.Ts).ToList(), ApplyMode.Live);
    }

    [Fact]
    public void AskUserQuestionWithoutResult_IsAsking_ResultArrives_BackToWorking_EndToEnd()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        string transcript = Path.Combine(Projects, "C--w", "q1.jsonl");
        fs.Write(EventFile, EventLine(T0 + 100, "q1", "UserPromptSubmit"));
        fs.Write(transcript, TestSupport.Lines(
            TestSupport.User("q1", T0 + 200),
            TestSupport.Assistant("q1", "m1", T0 + 300, 5, 5, askId: "toolu_q")));
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);
        SessionTracker tracker = NewTracker();

        clock.Advance(1000);
        worker.PollOnce();
        foreach (IngestBatch b in Drain(worker))
        {
            Feed(tracker, b);
        }

        Assert.Equal(UnitState.Asking, tracker.View().Single(v => v.Sid == "q1").MainState);

        // A tool_result for some other tool does not answer the question.
        fs.Append(transcript, TestSupport.Lines(TestSupport.User("q1", T0 + 2000, toolUseId: "toolu_other")));
        clock.Advance(3000);
        worker.PollOnce();
        foreach (IngestBatch b in Drain(worker))
        {
            Feed(tracker, b);
        }

        Assert.Equal(UnitState.Asking, tracker.View().Single(v => v.Sid == "q1").MainState);

        fs.Append(transcript, TestSupport.Lines(TestSupport.User("q1", T0 + 4000, toolUseId: "toolu_q")));
        clock.Advance(3000);
        worker.PollOnce();
        foreach (IngestBatch b in Drain(worker))
        {
            Feed(tracker, b);
        }

        Assert.Equal(UnitState.Working, tracker.View().Single(v => v.Sid == "q1").MainState);
    }

    [Fact]
    public void AutomationSession_WithItsSessionStart_IsDetectedAsWorking_NotExcluded_EndToEnd()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        fs.Write(EventFile, EventLine(T0 + 1, "auto1", "SessionStart", cwd: "C:/ci"));
        fs.Write(Path.Combine(Projects, "C--ci", "auto1.jsonl"), TestSupport.Lines(
            TestSupport.User("auto1", T0 + 100, entrypoint: "sdk-cli", cwd: "C:/ci"),
            TestSupport.Assistant("auto1", "ma", T0 + 200, 3, 3, entrypoint: "sdk-cli", cwd: "C:/ci", stopReason: "tool_use")));
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);
        SessionTracker tracker = NewTracker();

        clock.Advance(1000);
        worker.PollOnce();
        foreach (IngestBatch b in Drain(worker))
        {
            Feed(tracker, b);
        }

        SessionView view = tracker.View().Single(v => v.Sid == "auto1");
        Assert.Equal(UnitState.Working, view.MainState);
        Assert.True(view.Headless);
        Assert.Equal("C:/ci", view.Cwd);
    }

    [Fact]
    public void NoSessionAtAll_NothingIsWorking()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        IngestWorker worker = NewWorker(reader, NewScanner(fs), clock);
        SessionTracker tracker = NewTracker();

        for (int i = 0; i < 10; i++)
        {
            worker.PollOnce();
            foreach (IngestBatch b in Drain(worker))
            {
                Feed(tracker, b);
            }

            clock.Advance(1000);
        }

        Assert.Empty(tracker.View());
    }
}
