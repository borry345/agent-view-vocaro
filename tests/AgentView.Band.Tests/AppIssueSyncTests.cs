using System.Linq;
using AgentView.Core.Issues;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>R43/R46 (TA13-31): the hook silence verdict is mirrored into the issue book: raised while true, resolved when it clears.</summary>
public sealed class AppIssueSyncTests
{
    [Fact]
    public void Silence_verdicts_raise_one_issue_each_and_resolve_when_cleared()
    {
        var book = new AppIssueBook();
        AppIssueSync.HookSilence(book, new HookSilenceView(true, true, false), 100);
        Assert.Equal(2, book.UnresolvedCount);

        AppIssueSync.HookSilence(book, new HookSilenceView(true, true, false), 200);
        Assert.Equal(2, book.UnresolvedCount);

        AppIssueSync.HookSilence(book, new HookSilenceView(true, false, false), 300);
        Assert.Equal(AppIssueSync.HookSilentHandshake, book.Items.Single(i => !i.Resolved).SummaryKey);
    }

    /// <summary>F16: the pre-install hint is an info line, not a broken install.</summary>
    [Fact]
    public void Pre_install_hint_is_not_an_issue()
    {
        var book = new AppIssueBook();
        AppIssueSync.HookSilence(book, new HookSilenceView(false, false, true), 100);
        Assert.Empty(book.Items);
    }

    /// <summary>F16 install check: a broken install is one issue until a later check is Ok or the hooks are gone.</summary>
    [Fact]
    public void Install_check_raises_while_broken_only()
    {
        var book = new AppIssueBook();
        AppIssueSync.InstallCheck(book, true, 100);
        AppIssueSync.InstallCheck(book, true, 200);
        Assert.Equal(AppIssueSync.HookSilentInstall, Assert.Single(book.Items).SummaryKey);

        AppIssueSync.InstallCheck(book, false, 300);
        Assert.Equal(0, book.UnresolvedCount);
    }

    [Fact]
    public void Null_view_resolves_every_silence_issue()
    {
        var book = new AppIssueBook();
        AppIssueSync.HookSilence(book, new HookSilenceView(false, true, false), 100);
        Assert.Equal(1, book.UnresolvedCount);
        AppIssueSync.HookSilence(book, null, 200);
        Assert.Equal(0, book.UnresolvedCount);
    }
}
