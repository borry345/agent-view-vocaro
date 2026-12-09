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
        AppIssueSync.HookSilence(book, new HookSilenceView(true, false, true), 100);
        Assert.Equal(2, book.UnresolvedCount);
        Assert.Contains(book.Items, i => i.SummaryKey == AppIssueSync.HookSilentHandshake);
        Assert.Contains(book.Items, i => i.SummaryKey == AppIssueSync.HookSilentInstall);

        AppIssueSync.HookSilence(book, new HookSilenceView(true, false, true), 200);
        Assert.Equal(2, book.UnresolvedCount);

        AppIssueSync.HookSilence(book, new HookSilenceView(false, false, true), 300);
        Assert.Equal(1, book.UnresolvedCount);
        Assert.Equal(AppIssueSync.HookSilentInstall, book.Items.First(i => !i.Resolved).SummaryKey);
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
