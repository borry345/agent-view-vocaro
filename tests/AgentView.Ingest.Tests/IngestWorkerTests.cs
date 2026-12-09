using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class IngestWorkerTests
{
    private const string Projects = @"C:\fake\home\.claude\projects";
    private const string Events = @"C:\fake\local\agentview\events";
    private static readonly long T0 = TestSupport.Day0Ms;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    private static string EventLine(long ts, string sid, string ev = "PostToolUse") =>
        "{\"v\":1,\"ts\":" + ts + ",\"ev\":\"" + ev + "\",\"sid\":\"" + sid + "\",\"aid\":null,\"tool\":\"Bash\",\"cwd\":null,\"pm\":null,\"kind\":null}\n";

    private static (IngestWorker Worker, EventReader Events, TranscriptScanner Scanner) Create(FakeFileProbe fs, FakeClock clock)
    {
        var reader = new EventReader(Events, new EventCursor(null, 0, null, null), fs);
        var scanner = new TranscriptScanner(Projects, new Dictionary<string, FileCursor>(),
            new SeenIds(new Dictionary<string, SeenIdEntry>(), 0, 0, 7), fs);
        return (new IngestWorker(reader, scanner, clock, TestSupport.Timing()), reader, scanner);
    }

    private static List<IngestBatch> Drain(IngestWorker worker)
    {
        var batches = new List<IngestBatch>();
        while (worker.Reader.TryRead(out IngestBatch? batch))
        {
            batches.Add(batch);
        }

        return batches;
    }

    [Fact]
    public void PollOnce_ReportsBrokenEventSids_AndMarksTheEventPoll()
    {
        var fs = new FakeFileProbe();
        fs.Write(Path.Combine(Events, "events-2026-11-09.jsonl"), "{\"v\":2,\"ts\":1,\"sid\":\"bad\"}\n");
        (IngestWorker worker, _, _) = Create(fs, new FakeClock(T0 + 1000, 0));

        Assert.True(worker.PollOnce());
        IngestBatch batch = Assert.Single(Drain(worker));

        Assert.True(batch.EventPolled);
        Assert.Equal(new ParseFault("bad", null), Assert.Single(batch.Scan.Faults!));
    }

    [Fact]
    public void PollOnce_BatchCarriesEventsDeltasAndSnapshots()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0 + 1000, 0);
        fs.Write(Path.Combine(Events, "events-2026-11-09.jsonl"), EventLine(T0 + 1, "s1"));
        fs.Write(Path.Combine(Projects, "C--w", "s1.jsonl"), TestSupport.Lines(TestSupport.Assistant("s1", "m1", T0 + 2, 5, 5)));
        (IngestWorker worker, EventReader reader, _) = Create(fs, clock);

        Assert.True(worker.PollOnce());
        IngestBatch batch = Assert.Single(Drain(worker));

        Assert.Single(batch.Events);
        Assert.Equal(new[] { new TokenDelta("s1", null, "m1", T0 + 2, 10) }, batch.Scan.Deltas);
        Assert.Equal(reader.Cursor, batch.EventCursorAfter);
        Assert.NotNull(batch.TranscriptAfter);
        Assert.Equal(T0 + 1000, batch.TranscriptAfter!.LastIngestMs);
        Assert.True(batch.TranscriptAfter.SeenIds.ContainsKey("m1"));
    }

    [Fact]
    public void PollOnce_RespectsPeriods_AndSendsNullSnapshotsWhenUnchanged_M8()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        fs.Write(Path.Combine(Events, "events-2026-11-09.jsonl"), EventLine(T0 + 1, "s1"));
        (IngestWorker worker, _, _) = Create(fs, clock);
        worker.PollOnce();
        Drain(worker);

        clock.Advance(500);
        int calls = fs.TotalCalls;
        Assert.False(worker.PollOnce());
        Assert.Equal(calls, fs.TotalCalls);

        clock.Advance(1500);
        fs.Append(Path.Combine(Events, "events-2026-11-09.jsonl"), EventLine(T0 + 2, "s1"));
        Assert.True(worker.PollOnce());
        IngestBatch batch = Assert.Single(Drain(worker));
        Assert.Single(batch.Events);
        Assert.NotNull(batch.EventCursorAfter);
        Assert.Null(batch.TranscriptAfter);
    }

    [Fact]
    public void FirstEventOfSession_WatchesItsTranscript_F1()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        (IngestWorker worker, _, _) = Create(fs, clock);
        worker.PollOnce();
        Drain(worker);

        fs.Write(Path.Combine(Projects, "C--w", "s5.jsonl"), TestSupport.Lines(TestSupport.User("s5", T0 + 1)));
        fs.Write(Path.Combine(Events, "events-2026-11-09.jsonl"), EventLine(T0 + 1, "s5"));
        clock.Advance(3000);
        worker.PollOnce();

        Assert.Contains(Drain(worker).SelectMany(b => b.Scan.Signals), s => s.Sid == "s5" && s.Kind == SignalKind.Activity);
    }

    [Fact]
    public void BatchSnapshot_IsNotChangedByLaterPolls_TA17_4()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        string path = Path.Combine(Projects, "C--w", "s1.jsonl");
        fs.Write(path, TestSupport.Lines(TestSupport.Assistant("s1", "m1", T0 + 1)));
        (IngestWorker worker, _, _) = Create(fs, clock);
        worker.PollOnce();
        IngestBatch n = Assert.Single(Drain(worker));
        FileCursor cursorN = n.TranscriptAfter!.Cursors["s1"];

        fs.Append(path, TestSupport.Lines(TestSupport.Assistant("s1", "m2", T0 + 2)));
        clock.Advance(3000);
        worker.PollOnce();
        IngestBatch n1 = Assert.Single(Drain(worker));

        Assert.Equal(cursorN, n.TranscriptAfter.Cursors["s1"]);
        Assert.False(n.TranscriptAfter.SeenIds.ContainsKey("m2"));
        Assert.True(n1.TranscriptAfter!.SeenIds.ContainsKey("m2"));
        Assert.True(n1.TranscriptAfter.Cursors["s1"].Offset > cursorN.Offset);
    }

    [Fact]
    public async Task SetPausedTrue_WaitsForInFlightPoll_ThenNoMoreProbeCalls_TA17_4Async()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        fs.Write(Path.Combine(Events, "events-2026-11-09.jsonl"), EventLine(T0 + 1, "s1"));
        fs.Write(Path.Combine(Projects, "C--w", "s1.jsonl"), TestSupport.Lines(TestSupport.User("s1", T0)));
        using var inPoll = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        int blockOnce = 1;
        fs.OnCall = () =>
        {
            if (Interlocked.Exchange(ref blockOnce, 0) == 1)
            {
                inPoll.Set();
                release.Wait(Deadline);
            }
        };
        (IngestWorker worker, _, _) = Create(fs, clock);

        worker.Start();
        Assert.True(inPoll.Wait(Deadline), "worker never entered a poll");
        Task pause = Task.Run(() => worker.SetPaused(true));

        // The worker is blocked inside the probe, so the synchronous pause cannot have returned.
        Assert.False(pause.IsCompleted);
        release.Set();
        await pause.WaitAsync(Deadline);
        int callsAtPause = fs.TotalCalls;

        worker.Stop();
        Assert.Equal(callsAtPause, fs.TotalCalls);
        Assert.NotEmpty(Drain(worker));
    }

    [Fact]
    public async Task Resume_AfterPause_PollsAgainAsync()
    {
        var fs = new FakeFileProbe();
        var clock = new FakeClock(T0, 0);
        (IngestWorker worker, _, _) = Create(fs, clock);
        worker.SetPaused(true);
        worker.Start();
        worker.SetPaused(true);
        Assert.Equal(0, fs.TotalCalls);

        fs.Write(Path.Combine(Events, "events-2026-11-09.jsonl"), EventLine(T0 + 1, "s1"));
        worker.SetPaused(false);
        Assert.True(await worker.Reader.WaitToReadAsync().AsTask().WaitAsync(Deadline));
        worker.Stop();
        Assert.Contains(Drain(worker), b => b.Events.Count == 1);
    }
}
