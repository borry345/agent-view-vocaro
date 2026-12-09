using System;
using System.Collections.Generic;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>F13 session tooltip: header label · folder, body by state with the stay time, footer working/total rows (F15: tool names only).</summary>
public sealed class TooltipModelTests
{
    private const long Now = 10 * 60_000;

    private static readonly IReadOnlyDictionary<string, string> Strings = GameDataLoader.Load(string.Empty).Data.Strings.Strings;

    private static string Text(string key) => Strings.TryGetValue(key, out string? v) ? v : key;

    private static SessionCard WorkingCard(long since = 7 * 60_000, bool isNull = false, string? folder = "proj") =>
        Card("s1", UnitState.Working, since, isNull: isNull) with { Label = "Fix bug", FolderLabel = folder };

    private static SessionView View(string? tool = null, bool wait = false) =>
        new("s1", null, UnitState.Working, 0, new[] { MainUnit("s1", UnitState.Working, tool: tool) }, false, UnitState.Working, SubagentWait: wait);

    [Fact]
    public void Header_is_label_and_folder()
    {
        TooltipView t = TooltipModel.Build(WorkingCard(), View(), Now, Text);
        Assert.Equal("Fix bug · proj", t.Header);
    }

    [Fact]
    public void Header_without_folder_is_just_the_label() =>
        Assert.Equal("Fix bug", TooltipModel.Build(WorkingCard(folder: null), View(), Now, Text).Header);

    [Fact]
    public void Null_card_header_starts_with_the_unassigned_name() =>
        Assert.Equal("(미배정) Fix bug · proj", TooltipModel.Build(WorkingCard(isNull: true), View(), Now, Text).Header);

    [Fact]
    public void Working_with_a_current_tool_names_the_tool_and_the_stay_time()
    {
        TooltipView t = TooltipModel.Build(WorkingCard(), View(tool: "Edit"), Now, Text);
        Assert.Equal("Edit 실행 중 · 3분째", t.Body);
    }

    [Fact]
    public void Working_without_a_tool_shows_the_state_name()
    {
        Assert.Equal("일하는 중 · 3분째", TooltipModel.Build(WorkingCard(), View(), Now, Text).Body);
    }

    [Fact]
    public void Subagent_wait_shows_the_waiting_text_with_the_stay_time()
    {
        TooltipView t = TooltipModel.Build(WorkingCard(), View(tool: "Edit", wait: true), Now, Text);
        Assert.Equal("하위 에이전트 응답 대기 · 3분째", t.Body);
    }

    [Fact]
    public void Other_states_show_the_state_name()
    {
        SessionCard hum = Card("s1", UnitState.Humming, 9 * 60_000) with { Label = "x" };
        Assert.Equal("콧노래 중 · 1분째", TooltipModel.Build(hum, null, Now, Text).Body);
        SessionCard idle = Card(null, null) with { Label = "미쿠" };
        Assert.Equal("쉬는 중", TooltipModel.Build(idle, null, Now, Text).Body);
    }

    [Fact]
    public void Footer_counts_working_rows_over_all_rows_and_is_empty_without_rows()
    {
        SessionCard c = WorkingCard() with
        {
            Rows = new[]
            {
                new SubagentRow("a1", 2, RowDot.Working, "x", false),
                new SubagentRow("a2", 3, RowDot.Done, "y", false),
                new SubagentRow("a3", 4, RowDot.Calling, "z", true),
            },
        };
        Assert.Equal("하위 에이전트 1/3", TooltipModel.Build(c, View(), Now, Text).Footer);
        Assert.Null(TooltipModel.Build(WorkingCard(), View(), Now, Text).Footer);
    }

    [Fact]
    public void Stay_time_never_goes_negative()
    {
        Assert.Equal("일하는 중 · 0분째", TooltipModel.Build(WorkingCard(since: Now + 5000), View(), Now, Text).Body);
    }
}
