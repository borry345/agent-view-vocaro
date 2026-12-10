using AgentView.App.Win32;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA23-7: which top level windows characters can stand on.</summary>
public sealed class WindowTopsTests
{
    private static readonly WindowFacts Normal = new(Visible: true, Minimized: false, Cloaked: false, ToolWindow: false, ClickThrough: false,
        ProcessId: 42, ClassName: "Notepad", Width: 800, Height: 600);

    [Fact]
    public void A_visible_normal_window_counts() => Assert.True(WindowTops.Counts(Normal, ownProcessId: 1));

    [Theory]
    [InlineData("hidden")]
    [InlineData("minimized")]
    [InlineData("cloaked")]
    [InlineData("tool")]
    [InlineData("overlay")]
    [InlineData("own")]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Shell_TrayWnd")]
    [InlineData("flat")]
    public void Others_do_not(string what)
    {
        WindowFacts f = what switch
        {
            "hidden" => Normal with { Visible = false },
            "minimized" => Normal with { Minimized = true },
            "cloaked" => Normal with { Cloaked = true },
            "tool" => Normal with { ToolWindow = true },
            "overlay" => Normal with { ClickThrough = true },
            "own" => Normal with { ProcessId = 1 },
            "flat" => Normal with { Width = 0 },
            _ => Normal with { ClassName = what },
        };

        Assert.False(WindowTops.Counts(f, ownProcessId: 1));
    }

    [Fact]
    public void Reading_the_real_desktop_does_not_throw() => Assert.NotNull(WindowTops.Read());
}
