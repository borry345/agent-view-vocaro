using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Issues;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>R43: runtime ledger of app issues (TA13-31, 33, 35): merge, resolve, newest first, version.</summary>
public sealed class AppIssueBookTests
{
    private static IReadOnlyList<KeyValuePair<string, string>> File(string name) =>
        new[] { new KeyValuePair<string, string>("file", name) };

    private static readonly IReadOnlyList<KeyValuePair<string, string>> NoArgs = new List<KeyValuePair<string, string>>();

    [Fact]
    public void Raise_adds_one_unresolved_issue_with_its_actions()
    {
        var book = new AppIssueBook();
        string id = book.Raise(AppIssueKind.DataFile, "ui.issue.data_file", File("mood.json"), 100);
        AppIssue issue = Assert.Single(book.Items);
        Assert.Equal(id, issue.Id);
        Assert.Equal(AppIssueKind.DataFile, issue.Kind);
        Assert.Equal(100, issue.RaisedAtMs);
        Assert.False(issue.Resolved);
        Assert.Equal(new[] { IssueAction.OpenFolder, IssueAction.RestoreDefault }, issue.Actions);
        Assert.Equal(1, book.UnresolvedCount);
    }

    [Fact]
    public void Same_kind_key_and_args_while_unresolved_is_one_issue()
    {
        var book = new AppIssueBook();
        string a = book.Raise(AppIssueKind.SaveWrite, "ui.issue.save_write", NoArgs, 100);
        string b = book.Raise(AppIssueKind.SaveWrite, "ui.issue.save_write", NoArgs, 200);
        Assert.Equal(a, b);
        Assert.Single(book.Items);
        Assert.Equal(100, book.Items[0].RaisedAtMs);
    }

    [Fact]
    public void Different_args_or_keys_are_separate_issues()
    {
        var book = new AppIssueBook();
        book.Raise(AppIssueKind.DataFile, "ui.issue.data_file", File("a.json"), 1);
        book.Raise(AppIssueKind.DataFile, "ui.issue.data_file", File("b.json"), 2);
        book.Raise(AppIssueKind.HookSilent, "ui.issue.hook_silent_install", NoArgs, 3);
        book.Raise(AppIssueKind.HookSilent, "ui.issue.hook_silent_handshake", NoArgs, 4);
        book.Raise(AppIssueKind.HookSilent, "ui.issue.hook_silent_activity", NoArgs, 5);
        Assert.Equal(5, book.UnresolvedCount);
    }

    [Fact]
    public void Resolved_issue_stays_listed_and_a_new_raise_makes_a_new_one()
    {
        var book = new AppIssueBook();
        string a = book.Raise(AppIssueKind.SaveWrite, "ui.issue.save_write", NoArgs, 100);
        Assert.True(book.Resolve(a, 150));
        Assert.False(book.Resolve(a, 160));
        Assert.False(book.Resolve("nope", 160));
        Assert.Equal(0, book.UnresolvedCount);
        Assert.True(book.Items[0].Resolved);
        Assert.Equal(150, book.Items[0].ResolvedAtMs);

        string b = book.Raise(AppIssueKind.SaveWrite, "ui.issue.save_write", NoArgs, 300);
        Assert.NotEqual(a, b);
        Assert.Equal(2, book.Items.Count);
        Assert.Equal(1, book.UnresolvedCount);
    }

    [Fact]
    public void Resolve_kind_resolves_every_unresolved_of_that_kind_and_reports_the_count()
    {
        var book = new AppIssueBook();
        book.Raise(AppIssueKind.HookSilent, "ui.issue.hook_silent_install", NoArgs, 1);
        book.Raise(AppIssueKind.HookSilent, "ui.issue.hook_silent_activity", NoArgs, 2);
        book.Raise(AppIssueKind.SaveWrite, "ui.issue.save_write", NoArgs, 3);
        Assert.Equal(2, book.ResolveKind(AppIssueKind.HookSilent, 10));
        Assert.Equal(0, book.ResolveKind(AppIssueKind.HookSilent, 11));
        Assert.Equal(1, book.UnresolvedCount);
    }

    [Fact]
    public void Items_are_newest_first_resolved_ones_keep_their_place()
    {
        var book = new AppIssueBook();
        string a = book.Raise(AppIssueKind.DataFile, "k", File("a"), 1);
        book.Raise(AppIssueKind.DataFile, "k", File("b"), 2);
        book.Raise(AppIssueKind.DataFile, "k", File("c"), 3);
        book.Resolve(a, 5);
        Assert.Equal(new[] { "c", "b", "a" }, book.Items.Select(i => i.SummaryArgs[0].Value).ToArray());
    }

    [Fact]
    public void Version_changes_only_when_something_changed()
    {
        var book = new AppIssueBook();
        long v0 = book.Version;
        string a = book.Raise(AppIssueKind.SaveWrite, "k", NoArgs, 1);
        long v1 = book.Version;
        Assert.True(v1 > v0);
        book.Raise(AppIssueKind.SaveWrite, "k", NoArgs, 2);
        Assert.Equal(v1, book.Version);
        book.Resolve(a, 3);
        long v2 = book.Version;
        Assert.True(v2 > v1);
        book.Resolve(a, 4);
        Assert.Equal(v2, book.Version);
    }

    [Theory]
    [InlineData(AppIssueKind.SaveLoad, "ui.issue.save_fresh", new[] { IssueAction.OpenFolder })]
    [InlineData(AppIssueKind.SaveWrite, "ui.issue.save_write", new[] { IssueAction.Retry, IssueAction.OpenFolder })]
    [InlineData(AppIssueKind.HookSilent, "ui.issue.hook_silent_install", new[] { IssueAction.ReinstallHooks })]
    [InlineData(AppIssueKind.HookSilent, "ui.issue.hook_silent_handshake", new[] { IssueAction.OpenSettings })]
    [InlineData(AppIssueKind.HookSilent, "ui.issue.hook_silent_activity", new[] { IssueAction.OpenSettings })]
    public void Actions_follow_the_table(AppIssueKind kind, string key, IssueAction[] expected)
    {
        var book = new AppIssueBook();
        book.Raise(kind, key, NoArgs, 1);
        Assert.Equal(expected, book.Items[0].Actions);
    }
}
