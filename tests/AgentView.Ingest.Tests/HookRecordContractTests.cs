using System;
using System.Linq;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Ingest.Tests;

/// <summary>
/// R10 contract between the duplicated Hook.HookRecord and Core.Types.HookEvent: a line written by the built hook exe is read
/// back with the single parser and every field matches, and the key set is exactly the fourteen R10 v2 keys.
/// </summary>
public sealed class HookRecordContractTests
{
    public static readonly string[] R10Keys =
        { "v", "ts", "ev", "sid", "aid", "tool", "cwd", "pm", "kind", "host_pid", "ancestors", "agent_type", "session_title", "bg_subagents" };

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static string RunHook(TempDirectory temp, string stdin, params string[] args)
    {
        string local = temp.Combine("local");
        ProcessResult run = TestSupport.RunProcess(TestSupport.HookExe(), args, Encoding.UTF8.GetBytes(stdin), local, Timeout);
        Assert.True(run.Clean, run.Describe());
        Assert.Equal(string.Empty, run.Stdout);
        return Assert.Single(TestSupport.EventLines(local));
    }

    private static string[] Keys(string line)
    {
        using JsonDocument doc = JsonDocument.Parse(line);
        return doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
    }

    [Fact]
    public void FullPayload_RoundTripsThroughEventRecordParser()
    {
        using var temp = new TempDirectory();
        long before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string line = RunHook(temp,
            "{\"session_id\":\"sid-1\",\"agent_id\":\"a9\",\"tool_name\":\"Bash\",\"cwd\":\"C:\\\\work\\\\\uD55C\uAE00\",\"permission_mode\":\"plan\"," +
            "\"hook_event_name\":\"Notification\",\"transcript_path\":\"C:\\\\secret\\\\t.jsonl\",\"tool_input\":{\"command\":\"" + TestSupport.BodyMarker + "\"}}",
            "--av-hook", "agentview-v1", "--event", "Notification", "--kind", "idle_prompt");
        long after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        HookEvent? ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line));

        Assert.NotNull(ev);
        Assert.InRange(ev!.Ts, before, after);
        Assert.Equal(new HookEvent(ev.Ts, "Notification", "sid-1", "a9", "Bash", "C:\\work\\\uD55C\uAE00", "plan", "idle_prompt") { HostPid = ev.HostPid, Ancestors = ev.Ancestors }, ev);
        Assert.NotNull(ev.Ancestors);
        Assert.Equal(Environment.ProcessId, ev.Ancestors![0].Pid);
        Assert.Equal(R10Keys, Keys(line));
    }

    [Fact]
    public void MinimalPayload_StillWritesAllKeys_WithNulls()
    {
        using var temp = new TempDirectory();
        string line = RunHook(temp, "{\"session_id\":\"s\"}", "--av-hook", "agentview-v1", "--event", "Stop");

        Assert.Equal(R10Keys, Keys(line));
        HookEvent ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line))!;
        Assert.Equal(new HookEvent(ev.Ts, "Stop", "s", null, null, null, null, null) { HostPid = ev.HostPid, Ancestors = ev.Ancestors }, ev);
    }

    [Fact]
    public void MetaFields_AreCopiedAndForbiddenOnesIgnored_TA1_28()
    {
        using var temp = new TempDirectory();
        string m = TestSupport.BodyMarker;
        string line = RunHook(temp,
            "{\"session_id\":\"s\",\"agent_type\":\"\",\"session_title\":\"" + m + "-title\",\"last_assistant_message\":\"" + m + "\"," +
            "\"agent_transcript_path\":\"" + m + "\",\"reason\":\"" + m + "\",\"background_tasks\":[{\"type\":\"subagent\",\"description\":\"" + m +
            "\",\"command\":\"" + m + "\"},{\"type\":\"shell\"},{\"type\":\"subagent\"},{\"type\":\"monitor\"}]}",
            "--av-hook", "agentview-v1", "--event", "Stop");

        Assert.DoesNotContain(m, line, StringComparison.Ordinal); // session_title is SessionStart only
        HookEvent ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line))!;
        Assert.Equal(2, ev.BgSubagents);
        Assert.Equal(string.Empty, ev.AgentType);
        Assert.Null(ev.SessionTitle);
    }

    [Fact]
    public void SessionStart_CarriesTheTitle_AndNoBackgroundCount()
    {
        using var temp = new TempDirectory();
        string line = RunHook(temp, "{\"session_id\":\"s\",\"session_title\":\"my title\",\"background_tasks\":[]}",
            "--av-hook", "agentview-v1", "--event", "SessionStart");

        HookEvent ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line))!;
        Assert.Equal("my title", ev.SessionTitle);
        Assert.Null(ev.BgSubagents);
        Assert.Null(ev.AgentType);
    }

    [Fact]
    public void SessionEnd_CollectsNoProcessData_TA1_38()
    {
        using var temp = new TempDirectory();
        string line = RunHook(temp, "{\"session_id\":\"s\"}", "--av-hook", "agentview-v1", "--event", "SessionEnd");

        HookEvent ev = EventRecordParser.Parse(Encoding.UTF8.GetBytes(line))!;
        Assert.Null(ev.HostPid);
        Assert.Null(ev.Ancestors);
    }
}
