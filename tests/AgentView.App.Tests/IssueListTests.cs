using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Issues;
using AgentView.Data;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>F13 app issue list on the info tab (TA13-31, TA13-34): rows, texts and what each action does.</summary>
public sealed class IssueListTests
{
    internal static readonly UiText Text = new(GameDataLoader.Load(Path.Combine(Path.GetTempPath(), "agentview-no-override")).Data.Strings);

    private static KeyValuePair<string, string> Arg(string name, string value) => new(name, value);

    [Fact]
    public void Rows_are_newest_first_with_summary_kind_and_action_labels()
    {
        var book = new AppIssueBook();
        book.Raise(AppIssueKind.DataFile, IssueList.DataFileKey, new[] { Arg("file", "mood.json"), Arg("path", "/range") }, 1_000);
        book.Raise(AppIssueKind.SaveWrite, IssueList.SaveWriteKey, Array.Empty<KeyValuePair<string, string>>(), 2_000);

        IReadOnlyList<IssueRow> rows = IssueList.Rows(book.Items, Text, TimeZoneInfo.Utc);

        Assert.Equal(2, rows.Count);
        Assert.Equal(Text.Get("ui.issue.kind.save_write"), rows[0].Kind);
        Assert.Equal("00:00", rows[0].Time);
        Assert.Equal(Text.Get(IssueList.SaveWriteKey), rows[0].Summary);
        Assert.Equal(new[] { Text.Get("ui.issue.action.retry"), Text.Get("ui.issue.action.open_folder") }, rows[0].Actions.Select(a => a.Label));
        Assert.Contains("mood.json", rows[1].Summary, StringComparison.Ordinal);
        Assert.Contains("/range", rows[1].Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void A_resolved_row_stays_and_has_no_buttons()
    {
        var book = new AppIssueBook();
        string id = book.Raise(AppIssueKind.SaveWrite, IssueList.SaveWriteKey, Array.Empty<KeyValuePair<string, string>>(), 1);
        book.Resolve(id, 2);

        IssueRow row = Assert.Single(IssueList.Rows(book.Items, Text, TimeZoneInfo.Utc));

        Assert.True(row.Resolved);
        Assert.Empty(row.Actions);
    }

    [Theory]
    [InlineData("ui.issue.data_file")]
    [InlineData("ui.issue.data_file_peer")]
    [InlineData("ui.issue.save_restored")]
    [InlineData("ui.issue.save_fresh")]
    [InlineData("ui.issue.save_write")]
    [InlineData("ui.issue.hook_silent_install")]
    [InlineData("ui.issue.hook_silent_handshake")]
    [InlineData("ui.issue.hook_silent_activity")]
    [InlineData("ui.issue.pre_install_hint")]
    [InlineData("ui.issue.kind.data_file")]
    [InlineData("ui.issue.kind.save_load")]
    [InlineData("ui.issue.kind.save_write")]
    [InlineData("ui.issue.kind.hook_silent")]
    [InlineData("ui.issue.action.open_folder")]
    [InlineData("ui.issue.action.retry")]
    [InlineData("ui.issue.action.restore_default")]
    [InlineData("ui.issue.action.reinstall_hooks")]
    [InlineData("ui.issue.action.open_settings")]
    public void Every_issue_string_exists(string key) => Assert.True(Text.Has(key), key);

    [Fact]
    public void Disabling_a_user_file_renames_it_with_a_timestamp()
    {
        string dir = Directory.CreateTempSubdirectory("av-issue-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "mood.json"), "{");

            Assert.True(IssueList.DisableUserFile(dir, "mood.json", new DateTime(2026, 12, 10, 9, 8, 7)));

            Assert.False(File.Exists(Path.Combine(dir, "mood.json")));
            Assert.True(File.Exists(Path.Combine(dir, "mood.disabled-20261210-090807.json")));
            Assert.False(IssueList.DisableUserFile(dir, "mood.json", new DateTime(2026, 12, 10, 9, 8, 7)));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
