using System.Collections.Generic;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>R20 bubble table (ui.json bubble) through Core.Layout.Bubbles.</summary>
public sealed class BubblesTests
{
    [Theory]
    [InlineData(UnitState.Working, null)]
    [InlineData(UnitState.Asking, "?")]
    [InlineData(UnitState.Permission, "!")]
    [InlineData(UnitState.Humming, "~♪")]
    [InlineData(UnitState.Bored, "…")]
    [InlineData(UnitState.OffDuty, null)]
    public void R20_DefaultTable(UnitState state, string? expected)
    {
        Assert.Equal(expected, Bubbles.BubbleFor(state, Fx.Defaults.Ui));
    }

    [Fact]
    public void R20_ComesFromDataNotCode()
    {
        UiConfig ui = Fx.Defaults.Ui with
        {
            Bubble = new Dictionary<string, string?> { ["working"] = "W", ["asking"] = null },
        };

        Assert.Equal("W", Bubbles.BubbleFor(UnitState.Working, ui));
        Assert.Null(Bubbles.BubbleFor(UnitState.Asking, ui));
        Assert.Null(Bubbles.BubbleFor(UnitState.Permission, ui));
    }

    [Theory]
    [InlineData(UnitState.Working, "working")]
    [InlineData(UnitState.Asking, "asking")]
    [InlineData(UnitState.Permission, "permission")]
    [InlineData(UnitState.Humming, "humming")]
    [InlineData(UnitState.Bored, "bored")]
    [InlineData(UnitState.OffDuty, "off_duty")]
    public void StateId_MatchesDataSpellingAndStateStringKeys(UnitState state, string id)
    {
        Assert.Equal(id, Bubbles.StateId(state));
        Assert.True(Fx.Defaults.Strings.Strings.ContainsKey("state." + id));
    }
}
