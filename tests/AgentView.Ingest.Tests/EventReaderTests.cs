using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class EventReaderTests
{
    private const string Dir = @"C:\fake\local\agentview\events";
    private static readonly EventCursor Start = new(null, 0, null, null);

    private static string Line(long ts, string ev, string sid = "s1") =>
        "{\"v\":1,\"ts\":" + ts + ",\"ev\":\"" + ev + "\",\"sid\":\"" + sid + "\",\"aid\":null,\"tool\":null,\"cwd\":null,\"pm\":null,\"kind\":null}\n";

    private static string FilePath(string day) => Path.Combine(Dir, "events-" + day + ".jsonl");

    [Fact]
    public void Poll_ReadsFilesInNameOrder_AndAdvancesCursor()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath("2026-11-08"), Line(1, "Stop") + Line(2, "Stop"));
        fs.Write(FilePath("2026-11-09"), Line(3, "Stop"));
        fs.Write(Path.Combine(Dir, "other.jsonl"), Line(99, "Stop"));
        var reader = new EventReader(Dir, Start, fs);

        IReadOnlyList<HookEvent> events = reader.Poll();

        Assert.Equal(new long[] { 1, 2, 3 }, events.Select(e => e.Ts));
        Assert.Equal("events-2026-11-09.jsonl", reader.Cursor.File);
        Assert.Equal(Line(3, "Stop").Length, reader.Cursor.Offset);
        Assert.Null(reader.Cursor.Offsets);
        Assert.Empty(reader.Poll());
    }

    [Fact]
    public void Poll_LeavesPartialLine_AndCountsBrokenLines()
    {
        var fs = new FakeFileProbe();
        string full = Line(1, "Stop");
        fs.Write(FilePath("2026-11-09"), full + "garbage\n" + full.Substring(0, 10));
        var reader = new EventReader(Dir, Start, fs);

        Assert.Single(reader.Poll());
        Assert.Equal(1, reader.BrokenLines);

        fs.Append(FilePath("2026-11-09"), full.Substring(10));
        Assert.Single(reader.Poll());
    }

    [Fact]
    public void SavedCursor_ResumesAtOffset()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath("2026-11-09"), Line(1, "Stop") + Line(2, "Stop"));
        var reader = new EventReader(Dir, new EventCursor("events-2026-11-09.jsonl", Line(1, "Stop").Length, null, null), fs);

        Assert.Equal(new long[] { 2 }, reader.Poll().Select(e => e.Ts));
    }

    [Fact]
    public void MissingCursorFile_StartsAtFirstLaterFileOffsetZero()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath("2026-11-05"), Line(1, "Stop"));
        fs.Write(FilePath("2026-11-07"), Line(7, "Stop"));
        var reader = new EventReader(Dir, new EventCursor("events-2026-11-06.jsonl", 500, null, null), fs);

        Assert.Equal(new long[] { 7 }, reader.Poll().Select(e => e.Ts));
    }

    [Fact]
    public void ReplayAll_StopsBeforeCursor_AndDoesNotMoveIt_TA18()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath("2026-11-08"), Line(1, "Stop"));
        fs.Write(FilePath("2026-11-09"), Line(2, "Stop") + Line(3, "Stop"));
        var reader = new EventReader(Dir, Start, fs);
        var until = new EventCursor("events-2026-11-09.jsonl", Line(2, "Stop").Length, null, null);

        Assert.Equal(new long[] { 1, 2 }, reader.ReplayAll(until).Select(e => e.Ts));
        Assert.Equal(Start, reader.Cursor);
        Assert.Empty(reader.ReplayAll(Start));
    }

    [Fact]
    public void SeekEnd_SetsBaselineAtLastNewline_K3()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath("2026-11-08"), Line(1, "Stop"));
        fs.Write(FilePath("2026-11-09"), Line(2, "Stop") + "{\"v\":1");
        var reader = new EventReader(Dir, Start, fs);

        EventCursor end = reader.SeekEnd();

        Assert.Equal(new EventCursor("events-2026-11-09.jsonl", Line(2, "Stop").Length, null, null), end);
        fs.Append(FilePath("2026-11-09"), ",\"ts\":3,\"ev\":\"Stop\",\"sid\":\"s\"}\n" + Line(4, "Stop"));
        Assert.Equal(new long[] { 3, 4 }, reader.Poll().Select(e => e.Ts));
    }

    [Fact]
    public void Prune_KeepsCursorFileAndLater_DeletesOnlyOldEarlierFiles_TA18_3()
    {
        var fs = new FakeFileProbe();
        foreach (string day in new[] { "2026-10-20", "2026-10-25", "2026-11-01", "2026-11-02", "2026-11-09" })
        {
            fs.Write(FilePath(day), Line(1, "Stop"));
        }

        var reader = new EventReader(Dir, Start, fs);
        var saved = new EventCursor("events-2026-11-01.jsonl", 10, null, null);
        long now = TestSupport.Day0Ms + 1000; // 2026-11-09

        int deleted = reader.Prune(now, 7, saved);

        Assert.Equal(2, deleted);
        Assert.False(fs.Exists(FilePath("2026-10-20")));
        Assert.False(fs.Exists(FilePath("2026-10-25")));
        Assert.True(fs.Exists(FilePath("2026-11-01")));
        Assert.True(fs.Exists(FilePath("2026-11-02")));
        Assert.True(fs.Exists(FilePath("2026-11-09")));
    }

    [Fact]
    public void Prune_SwallowsDeleteFailures_TA18_3()
    {
        var fs = new FakeFileProbe { FailDelete = p => p.EndsWith("2026-10-20.jsonl", System.StringComparison.Ordinal) };
        fs.Write(FilePath("2026-10-20"), Line(1, "Stop"));
        fs.Write(FilePath("2026-10-21"), Line(1, "Stop"));
        fs.Write(FilePath("2026-11-09"), Line(1, "Stop"));
        var reader = new EventReader(Dir, Start, fs);

        int deleted = reader.Prune(TestSupport.Day0Ms, 7, new EventCursor("events-2026-11-09.jsonl", 0, null, null));

        Assert.Equal(1, deleted);
        Assert.True(fs.Exists(FilePath("2026-10-20")));
        Assert.Equal(0, reader.Prune(TestSupport.Day0Ms, 7, Start));
    }

    [Fact]
    public void Prune_OnRealLockedFile_DoesNotThrow()
    {
        using var temp = new AgentView.TestKit.TempDirectory();
        string old = Path.Combine(temp.Path, "events-2026-10-01.jsonl");
        File.WriteAllText(old, Line(1, "Stop"));
        File.WriteAllText(Path.Combine(temp.Path, "events-2026-11-09.jsonl"), Line(2, "Stop"));
        var reader = new EventReader(temp.Path, Start, new FileProbe());

        int deleted;
        using (new FileStream(old, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            deleted = reader.Prune(TestSupport.Day0Ms, 7, new EventCursor("events-2026-11-09.jsonl", 0, null, null));
        }

        Assert.Equal(0, deleted);
        Assert.True(File.Exists(old));
    }
}
