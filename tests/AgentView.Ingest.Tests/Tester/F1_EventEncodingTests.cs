using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Ingest.Tests.Tester;

/// <summary>
/// G1 tester, F1 and baseline 11: the hook writes non-ASCII text as \uXXXX escapes (the event file is pure ASCII and that is
/// not an R10 violation), and the reader restores the original characters. The hook runs as a process from a private exe copy
/// (TestSupport.HookExe), never from the shared build output, and never touches the real LOCALAPPDATA.
/// </summary>
public sealed class F1_EventEncodingTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly long T0 = TestSupport.Day0Ms;

    private static byte[] EventFileBytes(string localAppData)
    {
        string dir = Path.Combine(localAppData, "agentview", "events");
        return Directory.EnumerateFiles(dir, "events-*.jsonl").OrderBy(p => p, StringComparer.Ordinal)
            .SelectMany(File.ReadAllBytes).ToArray();
    }

    [Fact]
    public void HookWritesNonAsciiAsUnicodeEscapes_FileIsPureAscii_ParserRestoresTheCharacters()
    {
        using var temp = new TempDirectory();
        string local = temp.Combine("local");
        string cwd = "C:\\작업\\프로젝트 \uD83C\uDFB5";
        string stdin = JsonSerializer.Serialize(new { session_id = "세션-1", cwd, tool_name = "도구", agent_id = "에이전트" });

        ProcessResult run = TestSupport.RunProcess(TestSupport.HookExe(),
            new[] { "--av-hook", "agentview-v1", "--event", "PostToolUse" }, Encoding.UTF8.GetBytes(stdin), local, Timeout);
        Assert.True(run.Clean, run.Describe());

        byte[] file = EventFileBytes(local);
        Assert.NotEmpty(file);
        Assert.All(file, b => Assert.True(b < 0x80, "non-ASCII byte 0x" + b.ToString("X2") + " in the event file"));
        string text = Encoding.ASCII.GetString(file);
        Assert.Contains("\\uC138", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\\uD83C\\uDFB5", text, StringComparison.OrdinalIgnoreCase);

        string line = Assert.Single(text.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        HookEvent? ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line));
        Assert.NotNull(ev);
        Assert.Equal("세션-1", ev!.Sid);
        Assert.Equal("에이전트", ev.Aid);
        Assert.Equal("도구", ev.Tool);
        Assert.Equal(cwd, ev.Cwd);
    }

    [Fact]
    public void ReaderReadsEscapedAndRawUtf8Lines_AndReportsTheSameCharacters()
    {
        var fs = new FakeFileProbe();
        string path = @"C:\fake\local\agentview\events\events-2026-11-09.jsonl";
        fs.Write(path,
            "{\"v\":1,\"ts\":" + (T0 + 1) + ",\"ev\":\"Stop\",\"sid\":\"\\uC138\\uC158\",\"aid\":null,\"tool\":null,\"cwd\":\"C:\\\\\\uC791\\uC5C5\",\"pm\":null,\"kind\":null}\n" +
            "{\"v\":1,\"ts\":" + (T0 + 2) + ",\"ev\":\"Stop\",\"sid\":\"세션\",\"aid\":null,\"tool\":null,\"cwd\":\"C:\\\\작업\",\"pm\":null,\"kind\":null}\n");
        var reader = new EventReader(@"C:\fake\local\agentview\events", new EventCursor(null, 0, null, null), fs);

        var events = reader.Poll();

        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.Equal("세션", e.Sid));
        Assert.All(events, e => Assert.Equal(@"C:\작업", e.Cwd));
        Assert.Equal(0, reader.BrokenLines);
    }

    [Fact]
    public void NonAsciiSessionIds_FromSeveralHookRuns_KeepOneLineEachInOrder()
    {
        using var temp = new TempDirectory();
        string local = temp.Combine("local");
        foreach (string sid in new[] { "한글-a", "ascii-b", "日本語-c" })
        {
            ProcessResult run = TestSupport.RunProcess(TestSupport.HookExe(),
                new[] { "--av-hook", "agentview-v1", "--event", "Stop" },
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { session_id = sid })), local, Timeout);
            Assert.True(run.Clean, run.Describe());
        }

        string[] lines = TestSupport.EventLines(local);
        string[] sids = lines.Select(l => EventRecordParser.Parse(Encoding.UTF8.GetBytes(l))!.Sid).ToArray();

        Assert.Equal(new[] { "한글-a", "ascii-b", "日本語-c" }, sids);
    }
}
