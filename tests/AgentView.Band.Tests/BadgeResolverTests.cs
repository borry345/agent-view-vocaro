using AgentView.Core.Layout;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>R40: the first matching rule of badges.json gives the badge key (TA13 status badge).</summary>
public sealed class BadgeResolverTests
{
    private static readonly BadgesConfig Cfg = GameDataLoader.Load(string.Empty).Data.Badges;

    private static string Key(CardKind kind, UnitState? state, bool error = false, ExitCause? cause = null,
                              bool wait = false, bool complete = false) =>
        BadgeResolver.Resolve(new CardBadgeInput(kind, state, error, cause, wait, complete), Cfg);

    [Theory]
    [InlineData(UnitState.Permission, "badge_permission")]
    [InlineData(UnitState.Asking, "badge_asking")]
    [InlineData(UnitState.Working, "badge_working")]
    [InlineData(UnitState.Humming, "badge_humming")]
    [InlineData(UnitState.Bored, "badge_bored")]
    [InlineData(UnitState.OffDuty, "badge_off_duty")]
    public void Plain_state_gives_its_badge(UnitState state, string key) =>
        Assert.Equal(key, Key(CardKind.Session, state));

    [Fact]
    public void Idle_card_without_state_gets_the_last_unconditional_rule() =>
        Assert.Equal("badge_idle", Key(CardKind.Idle, null));

    [Fact]
    public void Error_beats_working_but_not_permission_or_asking()
    {
        Assert.Equal("badge_error", Key(CardKind.Session, UnitState.Working, error: true));
        Assert.Equal("badge_permission", Key(CardKind.Session, UnitState.Permission, error: true));
        Assert.Equal("badge_asking", Key(CardKind.Session, UnitState.Asking, error: true));
    }

    [Fact]
    public void Unplugged_off_duty_uses_the_unplugged_badge()
    {
        Assert.Equal("badge_unplugged", Key(CardKind.Session, UnitState.OffDuty, cause: ExitCause.Unplugged));
        Assert.Equal("badge_off_duty", Key(CardKind.Session, UnitState.OffDuty, cause: ExitCause.Normal));
    }

    [Fact]
    public void Subagent_wait_only_changes_working()
    {
        Assert.Equal("badge_subagent_wait", Key(CardKind.Session, UnitState.Working, wait: true));
        Assert.Equal("badge_humming", Key(CardKind.Session, UnitState.Humming, wait: true));
    }

    [Fact]
    public void Complete_effect_wins_over_humming_but_not_over_working()
    {
        Assert.Equal("badge_complete", Key(CardKind.Session, UnitState.Humming, complete: true));
        Assert.Equal("badge_working", Key(CardKind.Session, UnitState.Working, complete: true));
    }

    [Theory]
    [InlineData(true, false, false, RowDot.Calling)]
    [InlineData(false, true, false, RowDot.Error)]
    [InlineData(false, false, false, RowDot.Working)]
    [InlineData(false, false, true, RowDot.Done)]
    public void Row_dot_is_calling_over_error_over_working_over_done(bool calling, bool error, bool done, RowDot expected)
    {
        UnitState s = calling ? UnitState.Permission : UnitState.Working;
        var unit = new UnitStateView("s", "a", 1, s, 0, null, Error: error);
        Assert.Equal(expected, BadgeResolver.Dot(unit, done));
    }

    [Fact]
    public void Calling_row_dot_also_covers_asking() =>
        Assert.Equal(RowDot.Calling, BadgeResolver.Dot(new UnitStateView("s", "a", 1, UnitState.Asking, 0, null), false));
}
