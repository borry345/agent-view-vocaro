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
    [InlineData("{\"v\":2,\"ts\":1,\"ev\":\"Stop\",\"sid\":\"s\"}")]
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
    public void UnknownKeysAndMissingOptionals_AreTolerated()
    {
        HookEvent? ev = Parse("{\"v\":1,\"ts\":5,\"ev\":\"Stop\",\"sid\":\"s\",\"extra\":{\"deep\":[1,2]}}");

        Assert.Equal(new HookEvent(5, "Stop", "s", null, null, null, null, null), ev);
    }
}
