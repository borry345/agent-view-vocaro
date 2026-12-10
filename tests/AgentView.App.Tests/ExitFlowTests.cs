using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>F13: the exit confirm after a failed save (TA13-33) and the tray issue entry (TA13-34).</summary>
public sealed class ExitFlowTests
{
    [Theory]
    [InlineData(true, false, true, 1)]
    [InlineData(true, false, false, 1)]
    [InlineData(true, true, true, 0)]
    [InlineData(false, false, false, 0)]
    public void Asks_once_only_when_the_user_exits_with_a_failing_save(bool user, bool saveWorks, bool answer, int asked)
    {
        var scheduler = new SaveScheduler(() => saveWorks, new FakeClock());
        int calls = 0;

        bool exit = ExitFlow.MayExit(user, scheduler, () => { calls++; return answer; });

        Assert.Equal(asked, calls);
        Assert.Equal(asked == 0 || answer, exit);
    }

    [Fact]
    public void Exit_without_a_scheduler_does_not_ask()
    {
        Assert.True(ExitFlow.MayExit(true, null, () => throw new Xunit.Sdk.XunitException("asked")));
    }

    [Fact]
    public void Tray_issue_entry_exists_only_with_unresolved_issues()
    {
        UiText text = IssueListTests.Text;

        Assert.Null(IssueList.TrayLabel(0, text));
        Assert.Equal(text.Format("ui.tray.issues", ("count", "2")), IssueList.TrayLabel(2, text));
        Assert.True(text.Has("ui.tray.issues"));
        Assert.True(text.Has("ui.exit.save_failed_confirm"));
        Assert.True(text.Has("ui.exit.anyway"));
    }
}
