using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;
using Xunit.Abstractions;

namespace AgentView.Ingest.Tests;

/// <summary>Built hook exe as a process: M17 (WinExe stdin), R12/TA15-3 key set, exit code 0, no stdout, 4 KB truncation.</summary>
public sealed class HookProcessTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private readonly ITestOutputHelper _output;

    public HookProcessTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static (int Exit, string Stdout, string[] Lines) Run(TempDirectory temp, byte[] stdin, params string[] args)
    {
        string local = temp.Combine("local");
        ProcessResult run = TestSupport.RunProcess(TestSupport.HookExe(), args, stdin, local, Timeout);
        Assert.True(run.Clean, run.Describe());
        return (run.ExitCode, run.Stdout, TestSupport.EventLines(local));
    }

    /// <summary>PE optional header Subsystem: 2 = Windows GUI (WinExe), 3 = console (Exe).</summary>
    private static int Subsystem(string exe)
    {
        byte[] bytes = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(bytes, 0x3C);
        return BitConverter.ToUInt16(bytes, pe + 4 + 20 + 68);
    }

    [Fact]
    public void WinExe_ReadsRedirectedStdin_M17()
    {
        string exe = TestSupport.HookExe();
        int subsystem = Subsystem(exe);
        using var temp = new TempDirectory();
        var watch = Stopwatch.StartNew();

        (int exit, string stdout, string[] lines) = Run(temp, Encoding.UTF8.GetBytes("{\"session_id\":\"m17\",\"tool_name\":\"Read\"}"),
            "--av-hook", "agentview-v1", "--event", "PostToolUse");

        _output.WriteLine("M17 exe=" + Path.GetFileName(Path.GetDirectoryName(exe)) + " subsystem=" + subsystem + " exit=" + exit +
                          " lines=" + lines.Length + " elapsedMs=" + watch.ElapsedMilliseconds);
        Assert.Equal(2, subsystem);
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stdout);
        HookEvent? ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(Assert.Single(lines)));
        Assert.Equal("m17", ev!.Sid);
        Assert.Equal("Read", ev.Tool);
    }

    [Fact]
    public void BodyAndPathFields_NeverReachTheEventFile_TA15_3()
    {
        using var temp = new TempDirectory();
        string stdin = "{\"session_id\":\"s1\",\"hook_event_name\":\"PermissionRequest\",\"tool_name\":\"Bash\"," +
                       "\"tool_input\":{\"command\":\"" + TestSupport.BodyMarker + "\"},\"reason\":\"" + TestSupport.BodyMarker + "-reason\"," +
                       "\"tool_response\":\"" + TestSupport.BodyMarker + "\",\"background_tasks\":[\"" + TestSupport.BodyMarker + "\"]," +
                       "\"transcript_path\":\"C:/secret/" + TestSupport.BodyMarker + ".jsonl\",\"agent_transcript_path\":\"x\"}";

        (_, _, string[] lines) = Run(temp, Encoding.UTF8.GetBytes(stdin), "--av-hook", "agentview-v1", "--event", "PermissionRequest");

        string line = Assert.Single(lines);
        Assert.DoesNotContain(TestSupport.BodyMarker, line, StringComparison.Ordinal);
        using JsonDocument doc = JsonDocument.Parse(line);
        Assert.Equal(HookRecordContractTests.R10Keys, doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
    }

    [Fact]
    public void BrokenStdin_WritesEventNameOnly_ExitZero()
    {
        using var temp = new TempDirectory();

        (int exit, string stdout, string[] lines) = Run(temp, Encoding.UTF8.GetBytes("{not json"), "--av-hook", "agentview-v1", "--event", "Stop");

        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stdout);
        HookEvent? ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(Assert.Single(lines)));
        Assert.Equal(new HookEvent(ev!.Ts, "Stop", string.Empty, null, null, null, null, null) { HostPid = ev.HostPid, Ancestors = ev.Ancestors }, ev);
    }

    [Fact]
    public void NoEventName_WritesNothing_ExitZero()
    {
        using var temp = new TempDirectory();

        (int exit, string stdout, string[] lines) = Run(temp, Array.Empty<byte>());

        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stdout);
        Assert.Empty(lines);
    }

    [Fact]
    public void LongValues_AreCutAfterEscaping_LineStaysValidJson_Below4KB()
    {
        using var temp = new TempDirectory();
        string longCwd = "C:/" + string.Concat(Enumerable.Repeat("\uD55C\"\\\u0001\uD83C\uDFB5ab", 900));
        string stdin = JsonSerializer.Serialize(new { session_id = "long", cwd = longCwd, tool_name = new string('t', 3000) });

        (_, _, string[] lines) = Run(temp, Encoding.UTF8.GetBytes(stdin), "--av-hook", "agentview-v1", "--event", "PostToolUse");

        string line = Assert.Single(lines);
        Assert.True(Encoding.UTF8.GetByteCount(line) + 1 < 4096, "line bytes " + Encoding.UTF8.GetByteCount(line));
        HookEvent? ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line));
        Assert.NotNull(ev);
        Assert.Equal("long", ev!.Sid);
        Assert.StartsWith(ev.Cwd!, longCwd, StringComparison.Ordinal);
        Assert.StartsWith(ev.Tool!, new string('t', 3000), StringComparison.Ordinal);
    }
}
