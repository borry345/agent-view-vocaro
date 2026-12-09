using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using AgentView.Core.Time;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.Ingest;
using Xunit;

namespace AgentView.Integration.Tests.Tester;

/// <summary>
/// F17 idle performance. The CPU percentage (TA17-1) and the real timers are not measurable here (M8); these tests cover the
/// change-based polling contract (TA17-2), the poll period range (TA17-3) and the timer stop rule of the animation gate.
/// </summary>
public sealed class F17_IdleTests
{
    private static readonly TimeSpan IdleWindow = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan PausedWindow = TimeSpan.FromSeconds(4);

    [Fact]
    public void DetectionPollPeriods_AreInside2To5Seconds()
    {
        using var home = new Home();
        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(home.Paths.DataOverrideDir);
        Assert.Empty(issues);
        PollConfig poll = data.Timing.Poll;

        // events, transcripts and the directory mtime check are the detection polls (R13); the tree walk (30 s) and the hook
        // status check (30 s) are not file-change polls.
        foreach ((string name, int sec) in new[] { ("events_sec", poll.EventsSec), ("transcripts_sec", poll.TranscriptsSec), ("dir_mtime_sec", poll.DirMtimeSec) })
        {
            Assert.InRange(sec, 2, 5);
            Assert.True(sec >= 2 && sec <= 5, name);
        }
    }

    [Fact]
    public void UnchangedFiles_ArePolledWithoutReopeningThem_ChangedFilesAreReadOnce()
    {
        using var home = new Home();
        long t0 = home.T0;
        (GameData data, _) = GameDataLoader.Load(home.Paths.DataOverrideDir);
        home.AppendEvent("UserPromptSubmit", "s1", t0);
        home.AppendAssistant("s1", "m1", t0 + 1_000, 10_000);

        var probe = new CountingProbe();
        var events = new EventReader(home.Paths.EventsDir, new EventCursor(null, 0, null, null), probe);
        var seen = new SeenIds(new Dictionary<string, SeenIdEntry>(), t0, t0, data.Timing.Ingest.DedupeWindowDays);
        var transcripts = new TranscriptScanner(home.Paths.ProjectsDir, new Dictionary<string, FileCursor>(), seen, probe,
                                                data.Economy.Conversion.Weights);
        Assert.Single(events.Poll());
        transcripts.WatchSession("s1");
        ScanBatch first = transcripts.Poll(t0 + 2_000, fullWalk: true);
        Assert.Equal(10_000, first.Deltas.Sum(d => d.Total));
        Assert.True(probe.Opens > 0, "control: the first read opens the files");

        probe.Opens = 0;
        for (int i = 0; i < 6; i++)
        {
            Assert.Empty(events.Poll());
            ScanBatch idle = transcripts.Poll(t0 + 3_000 + (i * 3_000), fullWalk: i % 2 == 0);
            Assert.Empty(idle.Deltas);
            Assert.Empty(idle.Signals);
        }

        Assert.Equal(0, probe.Opens);

        // A change makes the next poll read exactly the new content.
        home.AppendEvent("PostToolUse", "s1", t0 + 30_000, tool: "Bash");
        home.AppendAssistant("s1", "m2", t0 + 31_000, 5_000);
        Assert.Single(events.Poll());
        ScanBatch changed = transcripts.Poll(t0 + 32_000, fullWalk: false);
        Assert.Equal(5_000, changed.Deltas.Sum(d => d.Total));
        Assert.True(probe.Opens > 0);
    }

    [Fact]
    public void IngestWorker_SendsNothingWhileIdleOrPaused_AndWakesOnChange()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = World.FirstRun(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        app.Pump(t0 + (2 * World.Sec));
        var worker = new IngestWorker(app.Events, app.Transcripts, new SystemClock(), app.Data.Timing);
        worker.Start();
        try
        {
            // Idle: several poll periods, including the first tree walk, produce no batch at all (no empty or cursor only batch).
            Assert.False(Arrives(worker, IdleWindow), "the worker sent a batch while nothing changed");

            // Paused (hook gate closed): a new line is not read until the worker resumes.
            worker.SetPaused(true);
            home.AppendEvent("PostToolUse", "s1", t0 + (10 * World.Sec), tool: "Bash");
            Assert.False(Arrives(worker, PausedWindow), "the paused worker read a file");
            worker.SetPaused(false);
            Assert.True(Arrives(worker, World.WorkerTimeout), "the resumed worker never delivered the new line");
            Assert.True(worker.Reader.TryRead(out IngestBatch? batch));
            Assert.Single(batch!.Events);
            Assert.Equal("PostToolUse", batch.Events[0].Ev);
        }
        finally
        {
            worker.Stop();
        }
    }

    [Fact]
    public void AnimationGate_RunsOnlyWhileSomeVisiblePoseHasMoreThanOneFrame()
    {
        MethodInfo run = Gate().GetMethod("ShouldRun", BindingFlags.Public | BindingFlags.Static)!;
        bool Should(params int[] frames) => (bool)run.Invoke(null, new object[] { frames })!;

        Assert.False(Should());
        Assert.False(Should(1));
        Assert.False(Should(1, 1, 1));
        Assert.False(Should(0, 1));
        Assert.True(Should(1, 2));
        Assert.True(Should(4));
        Assert.True(Should(1, 1, 3, 1));
    }

    private static Type Gate()
    {
        Assembly app = Assembly.Load("agentview");
        return app.GetType("AgentView.App.AnimationGate", throwOnError: true)!;
    }

    // Waits up to the window for a batch to become readable; false when the window passed without one.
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

    // File probe that counts how often a file is opened for reading.
    private sealed class CountingProbe : IFileProbe
    {
        private readonly FileProbe _inner = new();

        public int Opens { get; set; }

        public FileStat? Stat(string path) => _inner.Stat(path);

        public long? DirMtimeNs(string dir) => _inner.DirMtimeNs(dir);

        public IEnumerable<string> EnumerateFiles(string dir, string pattern) => _inner.EnumerateFiles(dir, pattern);

        public IEnumerable<string> EnumerateDirectories(string dir) => _inner.EnumerateDirectories(dir);

        public Stream OpenRead(string path)
        {
            Opens++;
            return _inner.OpenRead(path);
        }

        public bool TryDelete(string path) => _inner.TryDelete(path);
    }
}
