using System.Text;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class EventRecordParserTests
{
    private static HookEvent? Parse(string line) => EventRecordParser.Parse(Encoding.UTF8.GetBytes(line));

    [Fact]
    public void FullRecord_MapsEveryField()
    {
        HookEvent? ev = Parse("{\"v\":1,\"ts\":1794182400123,\"ev\":\"PermissionRequest\",\"sid\":\"s1\",\"aid\":\"a1\",\"tool\":\"Bash\",\"cwd\":\"C:\\\\w\",\"pm\":\"default\",\"kind\":null}");

        Assert.Equal(new HookEvent(1794182400123, "PermissionRequest", "s1", "a1", "Bash", "C:\\w", "default", null), ev);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("{\"v\":3,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\"}")]
    [InlineData("{\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\"}")]
    [InlineData("{\"v\":1,\"ev\":\"Stop\",\"sid\":\"s\"}")]
    [InlineData("{\"v\":1,\"ts\":1,\"sid\":\"s\"}")]
    [InlineData("{\"v\":1,\"ts\":1,\"ev\":\"Stop\"}")]
    [InlineData("{\"v\":1,\"ts\":1,\"ev\":\"Stop\",\"sid\":null}")]
    [InlineData("{\"v\":1,\"ts\":\"1\",\"ev\":\"Stop\",\"sid\":\"s\"}")]
    [InlineData("{\"v\":1,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\",\"tool\":5}")]
    [InlineData("{\"v\":1,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\"} trailing")]
    [InlineData("{\"v\":1,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\"")]
    [InlineData("")]
    public void BrokenOrInvalid_ReturnsNull(string line)
    {
        Assert.Null(Parse(line));
    }

    [Fact]
    public void V2Record_MapsTheNewKeys_TA1_18()
    {
        HookEvent ev = Parse("{\"v\":2,\"ts\":5,\"ev\":\"Stop\",\"sid\":\"s\",\"host_pid\":40,\"ancestors\":[[10,900],[40,null]],\"agent_type\":\"\",\"session_title\":\"t\",\"bg_subagents\":0}")!;

        Assert.Equal(40, ev.HostPid);
        Assert.Equal(new[] { new AncestorRef(10, 900), new AncestorRef(40, null) }, ev.Ancestors);
        Assert.Equal(string.Empty, ev.AgentType);
        Assert.Equal("t", ev.SessionTitle);
        Assert.Equal(0, ev.BgSubagents);
    }

    [Theory]
    [InlineData("{\"v\":2,\"ts\":\"x\",\"ev\":\"Stop\",\"sid\":\"s\"}", "s")]
    [InlineData("{\"v\":2,\"ts\":1,\"sid\":\"s\"}", "s")]
    [InlineData("{\"v\":2,\"ts\":1,\"ev\":\"Stop\",\"tool\":{\"a\":1},\"sid\":\"s\"}", "s")]
    [InlineData("{\"v\":2,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\",\"ancestors\":[[1]]}", "s")]
    [InlineData("{\"v\":2,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\"", null)]
    [InlineData("junk", null)]
    public void ReadableButWrongLine_ReportsItsSid(string line, string? sid)
    {
        ParseResult result = EventRecordParser.ParseDetailed(Encoding.UTF8.GetBytes(line));

        Assert.Null(result.Event);
        Assert.Equal(sid, result.SidIfBroken);
    }

    [Fact]
    public void UnknownKeysAndMissingOptionals_AreTolerated()
    {
        HookEvent? ev = Parse("{\"v\":1,\"ts\":5,\"ev\":\"Stop\",\"sid\":\"s\",\"extra\":{\"deep\":[1,2]}}");

        Assert.Equal(new HookEvent(5, "Stop", "s", null, null, null, null, null), ev);
    }
}
