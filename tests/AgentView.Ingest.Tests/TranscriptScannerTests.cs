using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class TranscriptScannerTests
{
    private const string Projects = @"C:\fake\home\.claude\projects";
    private const string SlugA = "C--work-demo";
    private const string SlugB = "C--work-other";
    private static readonly long T0 = TestSupport.Day0Ms;

    private static string MainPath(string slug, string sid) => Path.Combine(Projects, slug, sid + ".jsonl");

    private static string SubPath(string slug, string sid, string aid) => Path.Combine(Projects, slug, sid, "subagents", "agent-" + aid + ".jsonl");

    private static TranscriptScanner Scanner(FakeFileProbe fs, IDictionary<string, FileCursor>? cursors = null, long firstRun = 0, long lastIngest = 0) =>
        new(Projects, cursors ?? new Dictionary<string, FileCursor>(), new SeenIds(new Dictionary<string, SeenIdEntry>(), firstRun, lastIngest, 7), fs);

    private static string Hash8(string slug) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(slug)), 0, 4).ToLowerInvariant();

    [Fact]
    public void Poll_EmitsDeltasAndSignals_FromAllowListedFields()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(
            TestSupport.User("s1", T0 + 1),
            TestSupport.Assistant("s1", "msg_1", T0 + 2, 10, 20, askId: "toolu_ask"),
            TestSupport.User("s1", T0 + 3, toolUseId: "toolu_ask"),
            TestSupport.User("s1", T0 + 4, toolUseId: "toolu_2", denial: "user-reject"),
            TestSupport.User("s1", T0 + 5, interrupted: "msg_1"),
            TestSupport.Assistant("s1", "msg_2", T0 + 6, 1, 1, stopReason: "end_turn"),
            TestSupport.System("s1", T0 + 7, "turn_duration"),
            "{\"type\":\"attachment\",\"sessionId\":\"s1\"}",
            "broken line"));
        TranscriptScanner scanner = Scanner(fs);

        ScanBatch batch = scanner.Poll(T0 + 100, fullWalk: false);

        Assert.Equal(new[] { new TokenDelta("s1", null, "msg_1", T0 + 2, 30), new TokenDelta("s1", null, "msg_2", T0 + 6, 2) }, batch.Deltas);
        Assert.Contains(new TranscriptSignal("s1", null, T0 + 2, SignalKind.AskOpen, "toolu_ask"), batch.Signals);
        Assert.Contains(new TranscriptSignal("s1", null, T0 + 3, SignalKind.AskClose, "toolu_ask"), batch.Signals);
        Assert.Contains(new TranscriptSignal("s1", null, T0 + 4, SignalKind.Denied, null), batch.Signals);
        Assert.Contains(new TranscriptSignal("s1", null, T0 + 5, SignalKind.Interrupted, null), batch.Signals);
        Assert.Contains(new TranscriptSignal("s1", null, T0 + 6, SignalKind.TurnEnd, null), batch.Signals);
        Assert.Contains(new TranscriptSignal("s1", null, T0 + 7, SignalKind.TurnEnd, null), batch.Signals);
        Assert.Equal(6, batch.Signals.Count(s => s.Kind == SignalKind.Activity));
        Assert.Equal("C:/work/demo", batch.CwdSeen["s1"]);
        Assert.False(batch.Headless["s1"]);
        Assert.Equal(1, scanner.BrokenLines);
    }

    [Fact]
    public void ToolBlocks_YieldOpenAndCloseSignals_R48()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "t1"), TestSupport.Lines(
            "{\"type\":\"assistant\",\"sessionId\":\"t1\",\"timestamp\":\"2026-11-09T00:00:01Z\",\"message\":{\"content\":[{\"type\":\"tool_use\",\"id\":\"u1\",\"name\":\"Bash\",\"input\":{\"command\":\"secret\"}}]}}",
            "{\"type\":\"user\",\"sessionId\":\"t1\",\"timestamp\":\"2026-11-09T00:00:02Z\",\"message\":{\"content\":[{\"type\":\"tool_result\",\"tool_use_id\":\"u1\"}]}}"));

        ScanBatch batch = Scanner(fs).Poll(T0 + 100_000, fullWalk: true);

        TranscriptSignal open = Assert.Single(batch.Signals, s => s.Kind == SignalKind.ToolOpen);
        Assert.Equal(("u1", "Bash"), (open.Ref, open.ToolName));
        Assert.Equal("u1", Assert.Single(batch.Signals, s => s.Kind == SignalKind.ToolClose).Ref);
        Assert.Null(batch.AskContents);
    }

    [Fact]
    public void AskUserQuestion_CarriesQuestionsAndOptionLabelsOnly()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "q1"), TestSupport.Lines(
            "{\"type\":\"assistant\",\"sessionId\":\"q1\",\"timestamp\":\"2026-11-09T00:00:01Z\",\"message\":{\"content\":[{\"type\":\"tool_use\",\"id\":\"u1\",\"name\":\"AskUserQuestion\",\"input\":{\"questions\":[{\"question\":\"Which?\",\"header\":\"h\",\"options\":[{\"label\":\"A\",\"description\":\"d\"},{\"label\":\"B\"}]}]}}]}}"));

        AskContent ask = Assert.Single(Scanner(fs).Poll(T0 + 100_000, fullWalk: true).AskContents!);

        Assert.Equal(("q1", (string?)null, "u1"), (ask.Sid, ask.Aid, ask.ToolUseId));
        AskQuestion question = Assert.Single(ask.Questions);
        Assert.Equal("Which?", question.Text);
        Assert.Equal(new[] { "A", "B" }, question.Options);
    }

    [Fact]
    public void BrokenMiddleLine_IsAFault_ButABrokenLastLineIsNot()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "f1"), TestSupport.Lines(TestSupport.User("f1", T0 + 1), "broken", TestSupport.User("f1", T0 + 2)));
        fs.Write(MainPath(SlugA, "f2"), TestSupport.Lines(TestSupport.User("f2", T0 + 1), "broken"));

        ScanBatch batch = Scanner(fs).Poll(T0 + 100, fullWalk: true);

        Assert.Equal(new ParseFault("f1", null), Assert.Single(batch.Faults!));
    }

    [Fact]
    public void NewMainTranscript_ReportsItsStartOnce_R46()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "n1"), TestSupport.Lines(TestSupport.User("n1", T0 + 5), TestSupport.User("n1", T0 + 6)));
        fs.Write(SubPath(SlugA, "n1", "a1"), TestSupport.Lines(TestSupport.User("n1", T0 + 7)));
        TranscriptScanner scanner = Scanner(fs);

        Assert.Equal(new TranscriptStart("n1", T0 + 5), Assert.Single(scanner.Poll(T0 + 100, fullWalk: true).Starts!));
        fs.Append(MainPath(SlugA, "n1"), TestSupport.Lines(TestSupport.User("n1", T0 + 8)));
        Assert.Null(scanner.Poll(T0 + 200, fullWalk: false).Starts);
    }

    [Fact]
    public void SameMessageAcrossLinesAndFiles_IsCreditedOnce_TA3()
    {
        var fs = new FakeFileProbe();
        string line = TestSupport.Assistant("s1", "msg_dup", T0 + 1, 100, 0);
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(line, line, line));
        fs.Write(SubPath(SlugA, "s1", "a1"), TestSupport.Lines(TestSupport.Assistant("s1", "msg_dup", T0 + 1, 100, 0, agentId: "a1")));
        fs.Write(MainPath(SlugA, "s2"), TestSupport.Lines(TestSupport.Assistant("s2", "msg_dup", T0 + 5, 100, 0)));
        TranscriptScanner scanner = Scanner(fs);

        ScanBatch batch = scanner.Poll(T0 + 10, fullWalk: true);

        Assert.Equal(100, batch.Deltas.Sum(d => d.Total));
        fs.Append(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.Assistant("s1", "msg_dup", T0 + 20, 150, 0)));
        ScanBatch next = scanner.Poll(T0 + 30, fullWalk: false);
        Assert.Equal(new[] { new TokenDelta("s1", null, "msg_dup", T0 + 20, 50) }, next.Deltas);
    }

    [Fact]
    public void RecordsBeforeFirstRun_AreNotCredited_R5()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(
            TestSupport.Assistant("s1", "old", T0 - 10, 5, 5),
            TestSupport.Assistant("s1", "new", T0 + 10, 5, 5)));

        ScanBatch batch = Scanner(fs, firstRun: T0, lastIngest: T0).Poll(T0 + 20, fullWalk: false);

        Assert.Equal(new[] { "new" }, batch.Deltas.Select(d => d.MsgId));
    }

    [Fact]
    public void NewSlugFolderAndFile_FoundWithoutHookEvent_TA1_11()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0)));
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0 + 1, fullWalk: false);

        fs.Write(MainPath(SlugB, "s9"), TestSupport.Lines(TestSupport.User("s9", T0 + 5)));
        fs.Write(MainPath(SlugA, "s8"), TestSupport.Lines(TestSupport.User("s8", T0 + 6)));
        ScanBatch batch = scanner.Poll(T0 + 3001, fullWalk: false);

        Assert.Contains(new TranscriptSignal("s9", null, T0 + 5, SignalKind.Activity, null), batch.Signals);
        Assert.Contains(new TranscriptSignal("s8", null, T0 + 6, SignalKind.Activity, null), batch.Signals);
    }

    [Fact]
    public void SubagentOfActiveSession_FoundByFolderMtime_WithParentSidAndAid()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0)));
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0 + 1, fullWalk: false);

        fs.Write(SubPath(SlugA, "s1", "a7"), TestSupport.Lines(TestSupport.Assistant("s1", "msg_a", T0 + 2, 3, 4, agentId: "a7")));
        ScanBatch batch = scanner.Poll(T0 + 3001, fullWalk: false);

        Assert.Equal(new[] { new TokenDelta("s1", "a7", "msg_a", T0 + 2, 7) }, batch.Deltas);
        Assert.Contains("s1/a/a7", scanner.ExportState().Cursors.Keys);
    }

    [Fact]
    public void CursorKeys_AreSidBased_AndStateHoldsNoPathOrBody_K5_R12()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.Assistant("s1", "m", T0 + 1)));
        fs.Write(SubPath(SlugA, "s1", "a1"), TestSupport.Lines(TestSupport.User("s1", T0 + 2)));
        TranscriptScanner scanner = Scanner(fs);

        ScanBatch batch = scanner.Poll(T0 + 10, fullWalk: true);
        TranscriptState state = scanner.ExportState();

        Assert.Equal(new[] { "s1", "s1/a/a1" }, state.Cursors.Keys.OrderBy(k => k, StringComparer.Ordinal));
        string stateJson = JsonSerializer.Serialize(state);
        string batchJson = JsonSerializer.Serialize(batch);
        Assert.DoesNotContain(SlugA, stateJson, StringComparison.Ordinal);
        Assert.DoesNotContain("fake", stateJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TestSupport.BodyMarker, stateJson, StringComparison.Ordinal);
        Assert.DoesNotContain(TestSupport.BodyMarker, batchJson, StringComparison.Ordinal);
        Assert.DoesNotContain("fake", batchJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SameSidInTwoSlugFolders_SwitchesToHashedKeys_KeepingOffsets()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0 + 1)));
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0 + 2, fullWalk: false);
        long offsetA = scanner.ExportState().Cursors["s1"].Offset;

        fs.Write(MainPath(SlugB, "s1"), TestSupport.Lines(TestSupport.User("s1", T0 + 3)));
        ScanBatch batch = scanner.Poll(T0 + 3002, fullWalk: false);
        TranscriptState state = scanner.ExportState();

        Assert.Equal(new[] { "s1@" + Hash8(SlugA), "s1@" + Hash8(SlugB) }.OrderBy(k => k, StringComparer.Ordinal),
            state.Cursors.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(offsetA, state.Cursors["s1@" + Hash8(SlugA)].Offset);
        Assert.Equal(new long[] { T0 + 3 }, batch.Signals.Where(s => s.Kind == SignalKind.Activity).Select(s => s.Ts));
    }

    [Fact]
    public void UnchangedFiles_AreNeverOpened_Over100Polls_TA17_1()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0)));
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0, fullWalk: true);
        int opens = fs.OpenReadCalls;

        for (int i = 1; i <= 100; i++)
        {
            scanner.Poll(T0 + (i * 3000), fullWalk: i % 10 == 0);
        }

        Assert.Equal(opens, fs.OpenReadCalls);
    }

    [Fact]
    public void InactiveFile_IsNotStatedByNormalPoll_ButFullWalkReadsIt()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0)));
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0, fullWalk: true);
        long later = T0 + TranscriptScanner.DefaultActiveWindowMs + 1;

        int stats = fs.StatCalls;
        scanner.Poll(later, fullWalk: false);
        Assert.Equal(stats, fs.StatCalls);

        fs.NextMtimeMs = later;
        fs.Append(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", later)));
        Assert.Contains(scanner.Poll(later + 1, fullWalk: true).Signals, s => s.Ts == later);
    }

    [Fact]
    public void WatchSession_FindsTranscriptImmediately()
    {
        var fs = new FakeFileProbe();
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0, fullWalk: true);
        fs.Write(MainPath(SlugB, "hooked"), TestSupport.Lines(TestSupport.User("hooked", T0 + 1)));

        scanner.WatchSession("hooked");

        Assert.Contains(scanner.Poll(T0 + 2, fullWalk: false).Signals, s => s.Sid == "hooked");
    }

    [Fact]
    public void ExportState_IsImmutable_WhenScannerKeepsGoing()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.Assistant("s1", "m1", T0 + 1)));
        TranscriptScanner scanner = Scanner(fs);
        scanner.Poll(T0 + 2, fullWalk: true);
        TranscriptState snapshot = scanner.ExportState();
        string before = JsonSerializer.Serialize(snapshot);

        fs.Append(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.Assistant("s1", "m2", T0 + 3)));
        fs.Write(MainPath(SlugB, "s2"), TestSupport.Lines(TestSupport.Assistant("s2", "m3", T0 + 4)));
        scanner.Poll(T0 + 3005, fullWalk: true);

        Assert.Equal(before, JsonSerializer.Serialize(snapshot));
        Assert.False(snapshot.Cursors is Dictionary<string, FileCursor>);
        Assert.NotEqual(before, JsonSerializer.Serialize(scanner.ExportState()));
    }

    [Fact]
    public void Poll_SetsLastIngestToPollStart_AndHasChangesTracksExports()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.Assistant("s1", "m1", T0 + 1)));
        TranscriptScanner scanner = Scanner(fs);

        scanner.Poll(T0 + 50, fullWalk: true);
        Assert.True(scanner.HasChanges);
        Assert.Equal(T0 + 50, scanner.ExportState().LastIngestMs);
        Assert.False(scanner.HasChanges);
        scanner.Poll(T0 + 60, fullWalk: false);
        Assert.False(scanner.HasChanges);
    }

    [Fact]
    public void BaselineAll_ConsumesExistingContent_R5()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.Assistant("s1", "pre", T0 + 1)) + "{\"partial");
        TranscriptScanner scanner = Scanner(fs);

        IReadOnlyDictionary<string, FileCursor> baseline = scanner.BaselineAll();

        Assert.Equal(TestSupport.Lines(TestSupport.Assistant("s1", "pre", T0 + 1)).Length, baseline["s1"].Offset);
        Assert.Empty(scanner.Poll(T0 + 2, fullWalk: true).Deltas);
    }

    [Fact]
    public void DeletedTranscript_DropsCursor_AndShrunkFileRereads()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0 + 1), TestSupport.User("s1", T0 + 2)));
        var saved = new Dictionary<string, FileCursor> { ["gone"] = new FileCursor(10, 10, 10) };
        TranscriptScanner scanner = Scanner(fs, saved);
        scanner.Poll(T0 + 3, fullWalk: true);
        Assert.DoesNotContain("gone", scanner.ExportState().Cursors.Keys);

        fs.Write(MainPath(SlugA, "s1"), TestSupport.Lines(TestSupport.User("s1", T0 + 9)));
        Assert.Contains(scanner.Poll(T0 + 3004, fullWalk: false).Signals, s => s.Ts == T0 + 9);
    }

    [Fact]
    public void Headless_IsReportedForNonCliEntrypoint()
    {
        var fs = new FakeFileProbe();
        fs.Write(MainPath(SlugA, "h1"), TestSupport.Lines(TestSupport.User("h1", T0, entrypoint: "sdk-cli")));

        Assert.True(Scanner(fs).Poll(T0 + 1, fullWalk: true).Headless["h1"]);
    }
}
