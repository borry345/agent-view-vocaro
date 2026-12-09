using System.Text;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA14-2 unit parts: the mutex/pipe name rule and the "show" protocol (no mutex or pipe is created here).</summary>
public sealed class SingleInstanceTests
{
    [Fact]
    public void Name_IsAgentviewPlusFirst16HexOfSha256OfTheSid()
    {
        Assert.Equal("agentview-4c51f3baadf41ed2", SingleInstance.NameFor("S-1-5-21-111-222-333-1001"));
    }

    [Fact]
    public void Name_DiffersPerUserAndIsStable()
    {
        string a = SingleInstance.NameFor("S-1-5-21-1-2-3-1001");
        string b = SingleInstance.NameFor("S-1-5-21-1-2-3-1002");

        Assert.NotEqual(a, b);
        Assert.Equal(a, SingleInstance.NameFor("S-1-5-21-1-2-3-1001"));
        Assert.Matches("^agentview-[0-9a-f]{16}$", a);
    }

    [Fact]
    public void MutexName_IsSessionLocal()
    {
        Assert.Equal(@"Local\agentview-4c51f3baadf41ed2", SingleInstance.MutexNameFor(SingleInstance.NameFor("S-1-5-21-111-222-333-1001")));
    }

    [Theory]
    [InlineData("show\n", true)]
    [InlineData("show", true)]
    [InlineData("show\r\n", true)]
    [InlineData("hide\n", false)]
    [InlineData("shown\n", false)]
    [InlineData("", false)]
    public void ShowProtocol(string message, bool expected)
    {
        Assert.Equal(expected, SingleInstance.IsShowMessage(Encoding.UTF8.GetBytes(message)));
    }

    [Fact]
    public void ShowMessage_IsTheSpecBytes()
    {
        Assert.Equal("show\n", SingleInstance.ShowMessage);
        Assert.True(SingleInstance.IsShowMessage(Encoding.UTF8.GetBytes(SingleInstance.ShowMessage)));
    }
}
