using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>R21: card order permission, asking, working, humming, bored, off duty, resting.</summary>
public sealed class CardOrderTests
{
    private static List<string> Sorted(params SessionCard[] cards) =>
        cards.OrderBy(c => c, CardOrder.Instance).Select(c => c.Sid ?? "idle").ToList();

    [Fact]
    public void State_rank_decides_first()
    {
        var order = Sorted(Card("off", UnitState.OffDuty), Card("idle", null), Card("bor", UnitState.Bored), Card("hum", UnitState.Humming),
                           Card("wrk", UnitState.Working), Card("ask", UnitState.Asking), Card("per", UnitState.Permission));
        Assert.Equal(new[] { "per", "ask", "wrk", "hum", "bor", "off", "idle" }, order);
    }

    [Fact]
    public void Rank_values_follow_the_spec_numbers()
    {
        Assert.Equal(0, CardOrder.Rank(Card("a", UnitState.Permission)));
        Assert.Equal(5, CardOrder.Rank(Card("a", UnitState.OffDuty)));
        Assert.Equal(6, CardOrder.Rank(Card(null, null)));
    }

    [Fact]
    public void Real_character_comes_before_null_within_a_rank() =>
        Assert.Equal(new[] { "real", "nul" },
                     Sorted(Card("nul", UnitState.Working, since: 1, isNull: true), Card("real", UnitState.Working, since: 9)));

    [Fact]
    public void Longer_stay_comes_first_then_sid_ordinal()
    {
        var order = Sorted(Card("b", UnitState.Working, since: 5), Card("a", UnitState.Working, since: 5), Card("c", UnitState.Working, since: 2));
        Assert.Equal(new[] { "c", "a", "b" }, order);
    }

    [Fact]
    public void Idle_cards_compare_equal_so_a_stable_sort_keeps_roster_join_order()
    {
        var list = new[] { Card(null, null, charId: "z"), Card(null, null, charId: "a") };
        Assert.Equal(0, CardOrder.Instance.Compare(list[0], list[1]));
        Assert.Equal(new[] { "z", "a" }, list.OrderBy(c => c, CardOrder.Instance).Select(c => c.CharId!).ToArray());
    }
}
