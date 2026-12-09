using System.IO;
using System.Linq;
using System.Text;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class LineReaderTests
{
    private const string FilePath = @"C:\fake\events\a.jsonl";

    private static string[] Texts((System.Collections.Generic.IReadOnlyList<System.ReadOnlyMemory<byte>> Lines, FileCursor Next) result) =>
        result.Lines.Select(l => Encoding.UTF8.GetString(l.Span)).ToArray();

    [Fact]
    public void IncompleteLastLine_IsLeftForNextPoll_R4()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath, "one\ntwo\nthr");

        var first = LineReader.ReadNewLines(FilePath, new FileCursor(0, -1, -1), fs);
        Assert.Equal(new[] { "one", "two" }, Texts(first));
        Assert.Equal(8, first.Next.Offset);

        fs.Append(FilePath, "ee\n");
        var second = LineReader.ReadNewLines(FilePath, first.Next, fs);
        Assert.Equal(new[] { "three" }, Texts(second));
        Assert.Equal(14, second.Next.Offset);
    }

    [Fact]
    public void UnchangedSizeAndMtime_NeverOpens_TA17_1()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath, "a\nb\n");
        FileCursor cursor = LineReader.ReadNewLines(FilePath, new FileCursor(0, -1, -1), fs).Next;
        int opensBefore = fs.OpenReadCalls;

        for (int i = 0; i < 100; i++)
        {
            var result = LineReader.ReadNewLines(FilePath, cursor, fs);
            Assert.Empty(result.Lines);
            cursor = result.Next;
        }

        Assert.Equal(opensBefore, fs.OpenReadCalls);
    }

    [Fact]
    public void ShrunkFile_IsReadFromStart()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath, "aaaa\nbbbb\n");
        FileCursor cursor = LineReader.ReadNewLines(FilePath, new FileCursor(0, -1, -1), fs).Next;

        fs.Write(FilePath, "c\n");
        var result = LineReader.ReadNewLines(FilePath, cursor, fs);

        Assert.Equal(new[] { "c" }, Texts(result));
        Assert.Equal(2, result.Next.Offset);
    }

    [Fact]
    public void CrlfAndEmptyLines_AreTrimmedAndDropped()
    {
        var fs = new FakeFileProbe();
        fs.Write(FilePath, "x\r\n\r\n\ny\n");

        Assert.Equal(new[] { "x", "y" }, Texts(LineReader.ReadNewLines(FilePath, new FileCursor(0, -1, -1), fs)));
    }

    [Fact]
    public void MissingFile_ReturnsCursorUnchanged()
    {
        var fs = new FakeFileProbe();
        var cursor = new FileCursor(5, 10, 20);

        var result = LineReader.ReadNewLines(FilePath, cursor, fs);

        Assert.Empty(result.Lines);
        Assert.Same(cursor, result.Next);
    }

    [Fact]
    public void LastNewlineEnd_FindsBaselineOffset_OnRealFile()
    {
        using var temp = new TempDirectory();
        string path = temp.Combine("t.jsonl");
        File.WriteAllText(path, "a\n" + new string('x', 70_000) + "\npartial");

        Assert.Equal(2 + 70_000 + 1, LineReader.LastNewlineEnd(path, new FileProbe()));
        File.WriteAllText(path, "no newline");
        Assert.Equal(0, LineReader.LastNewlineEnd(path, new FileProbe()));
    }
}
