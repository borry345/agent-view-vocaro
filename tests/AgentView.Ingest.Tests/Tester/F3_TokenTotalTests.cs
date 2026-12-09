using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests.Tester;

/// <summary>
/// G1 tester, F3 on the ingest side: the token total that becomes currency. The total is a plain weighted sum of the four
/// direct usage keys (weights come from economy.json conversion.weights, all 1 in the default file), repeated message ids
/// pay once with their final usage, records before the first run are never paid, and sub-agent tokens belong to the session.
/// </summary>
public sealed class F3_TokenTotalTests
{
    private const string Projects = @"C:\fake\home\.claude\projects";
    private static readonly long T0 = TestSupport.Day0Ms;

    private static string MainPath(string sid) => Path.Combine(Projects, "C--w", sid + ".jsonl");

    private static TranscriptScanner Scanner(FakeFileProbe fs, TokenWeights? weights = null, long firstRun = 0, long lastIngest = 0,
                                             IDictionary<string, FileCursor>? cursors = null,
                                             IReadOnlyDictionary<string, SeenIdEntry>? seen = null) =>
        new(Projects, cursors ?? new Dictionary<string, FileCursor>(),
            new SeenIds(seen ?? new Dictionary<string, SeenIdEntry>(), firstRun, lastIngest, 7), fs, weights);

    private static long Sum(ScanBatch batch) => batch.Deltas.Sum(d => d.Total);

    [Fact]
    public void SameTotalInDifferentUsageKinds_GivesTheSameDelta_WithEqualWeights()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath("k"), TestSupport.Lines(
            TestSupport.Assistant("k", "only-input", T0 + 1, input: 100, output: 0),
            TestSupport.Assistant("k", "only-output", T0 + 2, input: 0, output: 100),
            TestSupport.Assistant("k", "only-create", T0 + 3, input: 0, output: 0, cacheCreate: 100),
            TestSupport.Assistant("k", "only-read", T0 + 4, input: 0, output: 0, cacheRead: 100),
            TestSupport.Assistant("k", "mixed", T0 + 5, input: 25, output: 25, cacheCreate: 25, cacheRead: 25)));

        ScanBatch batch = Scanner(fs, TestSupport.Ones).Poll(T0 + 100, fullWalk: true);

        Assert.Equal(5, batch.Deltas.Count);
        Assert.All(batch.Deltas, d => Assert.Equal(100, d.Total));
    }

    [Fact]
    public void ConfiguredWeights_ScaleEachKey_NestedCopiesAreNotCounted()
    {
        var fs = new FakeFileProbe();
        // The synthetic record also carries a nested "iterations" copy and a cache_creation object (999_999); neither may count.
        fs.Write(MainPath("w"), TestSupport.Lines(TestSupport.Assistant("w", "m", T0 + 1, input: 10, output: 20, cacheCreate: 30, cacheRead: 40)));

        ScanBatch batch = Scanner(fs, new TokenWeights(2, 3, 5, 7)).Poll(T0 + 100, fullWalk: true);

        // 10*2 + 20*3 + 30*5 + 40*7
        Assert.Equal(510, Assert.Single(batch.Deltas).Total);
    }

    [Fact]
    public void RepeatedMessageId_PaysTheFinalUsageOnce_AcrossLinesAndPolls()
    {
        var fs = new FakeFileProbe();
        string path = MainPath("r");
        fs.Write(path, TestSupport.Lines(
            TestSupport.Assistant("r", "m1", T0 + 1, input: 10, output: 5),
            TestSupport.Assistant("r", "m1", T0 + 2, input: 10, output: 40)));
        TranscriptScanner scanner = Scanner(fs);

        long first = Sum(scanner.Poll(T0 + 100, fullWalk: true));
        fs.Append(path, TestSupport.Lines(TestSupport.Assistant("r", "m1", T0 + 3, input: 10, output: 90)));
        long second = Sum(scanner.Poll(T0 + 200, fullWalk: true));
        fs.Append(path, TestSupport.Lines(TestSupport.Assistant("r", "m1", T0 + 4, input: 10, output: 90)));
        long third = Sum(scanner.Poll(T0 + 300, fullWalk: true));

        // Final usage of m1 = 10 + 90; the credits add up to exactly that, and an identical re-read pays nothing.
        Assert.Equal(100, first + second + third);
        Assert.Equal(0, third);
    }

    [Fact]
    public void RereadingAfterALostCursor_DoesNotPayTheSameMessagesAgain()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath("re"), TestSupport.Lines(
            TestSupport.Assistant("re", "m1", T0 + 1, input: 50, output: 50),
            TestSupport.Assistant("re", "m2", T0 + 2, input: 7, output: 3)));
        TranscriptScanner first = Scanner(fs);
        Assert.Equal(110, Sum(first.Poll(T0 + 100, fullWalk: true)));
        TranscriptState state = first.ExportState();

        // Restart with the saved seen ids but with the file cursor lost (rotation, manual edit): the file is read from 0 again.
        TranscriptScanner second = Scanner(fs, lastIngest: state.LastIngestMs, seen: state.SeenIds);
        ScanBatch again = second.Poll(T0 + 200, fullWalk: true);

        Assert.Equal(0, Sum(again));
    }

    [Fact]
    public void RecordsBeforeFirstRun_AreNeverPaid_RecordAtFirstRunInstantIs()
    {
        var fs = new FakeFileProbe();
        long firstRun = T0 + 1000;
        fs.Write(MainPath("fr"), TestSupport.Lines(
            TestSupport.Assistant("fr", "before", firstRun - 1, input: 10, output: 10),
            TestSupport.Assistant("fr", "at", firstRun, input: 1, output: 1),
            TestSupport.Assistant("fr", "after", firstRun + 1, input: 2, output: 2)));

        ScanBatch batch = Scanner(fs, firstRun: firstRun, lastIngest: firstRun).Poll(firstRun + 100, fullWalk: true);

        Assert.Equal(new[] { "at", "after" }, batch.Deltas.Select(d => d.MsgId).ToArray());
        Assert.Equal(6, Sum(batch));
    }

    [Fact]
    public void ZeroUsageMessage_YieldsNoDelta_ButStillCountsAsActivity()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath("z"), TestSupport.Lines(TestSupport.Assistant("z", "m0", T0 + 1, input: 0, output: 0)));

        ScanBatch batch = Scanner(fs).Poll(T0 + 100, fullWalk: true);

        Assert.Empty(batch.Deltas);
        Assert.Contains(batch.Signals, s => s.Sid == "z" && s.Kind == SignalKind.Activity);
    }

    [Fact]
    public void SubagentTokens_AreReportedWithTheParentSidAndTheirAid_ForTheSessionCharacter()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath("p"), TestSupport.Lines(TestSupport.Assistant("p", "main1", T0 + 1, input: 10, output: 10)));
        fs.Write(Path.Combine(Projects, "C--w", "p", "subagents", "agent-a9.jsonl"),
            TestSupport.Lines(TestSupport.Assistant("p", "sub1", T0 + 2, input: 30, output: 30, agentId: "a9")));

        ScanBatch batch = Scanner(fs).Poll(T0 + 100, fullWalk: true);

        Assert.Contains(new TokenDelta("p", null, "main1", T0 + 1, 20), batch.Deltas);
        Assert.Contains(new TokenDelta("p", "a9", "sub1", T0 + 2, 60), batch.Deltas);
    }

    [Fact]
    public void HugeUsageValues_SaturateInsteadOfOverflowing_NegativeCountsAsZero()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath("big"), TestSupport.Lines(
            TestSupport.Assistant("big", "huge", T0 + 1, input: long.MaxValue, output: long.MaxValue, cacheCreate: long.MaxValue, cacheRead: 5),
            TestSupport.Assistant("big", "neg", T0 + 2, input: -5, output: 7)));

        ScanBatch batch = Scanner(fs).Poll(T0 + 100, fullWalk: true);

        Assert.Equal(long.MaxValue, batch.Deltas.Single(d => d.MsgId == "huge").Total);
        Assert.Equal(7, batch.Deltas.Single(d => d.MsgId == "neg").Total);
    }
}
