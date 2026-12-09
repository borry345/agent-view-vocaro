using System.Collections.Generic;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>R55: cards stack top to bottom, whole cards only; what does not fit becomes "+N" and the "+N" row costs one HUD row.</summary>
public sealed class BandStackTests
{
    private static readonly HashSet<string> None = new();

    private static SessionCard[] Cards(int n)
    {
        var l = new SessionCard[n];
        for (int i = 0; i < n; i++)
        {
            l[i] = Card("s" + i, UnitState.Working);
        }

        return l;
    }

    [Fact]
    public void Everything_fits_when_there_is_room()
    {
        BandStackResult r = BandStack.Arrange(Cards(3), None, 1, double.PositiveInfinity, Cfg);
        Assert.Equal(3, r.VisibleCount);
        Assert.Equal(new double[] { 0, 100, 200 }, r.CardTops);
        Assert.Equal(300, r.HudTop);
        Assert.Equal(1, r.HudRows);
        Assert.Equal(324, r.Height);
    }

    [Fact]
    public void Exact_fit_has_no_overflow()
    {
        BandStackResult r = BandStack.Arrange(Cards(3), None, 1, 324, Cfg);
        Assert.Equal(3, r.VisibleCount);
        Assert.Equal(324, r.Height);
    }

    [Fact]
    public void Overflow_adds_a_hud_row_and_refits()
    {
        BandStackResult r = BandStack.Arrange(Cards(4), None, 1, 225, Cfg);
        Assert.Equal(1, r.VisibleCount);
        Assert.Equal(2, r.HudRows);
        Assert.Equal(148, r.Height);
        Assert.Equal(100, r.HudTop);
    }

    [Fact]
    public void Overflow_keeping_the_count_still_adds_the_hud_row()
    {
        BandStackResult r = BandStack.Arrange(Cards(3), None, 1, 320, Cfg);
        Assert.Equal(2, r.VisibleCount);
        Assert.Equal(2, r.HudRows);
        Assert.Equal(248, r.Height);
    }

    [Fact]
    public void Expanded_card_pushes_the_next_card_down_and_lists_row_tops()
    {
        SessionCard[] cards = { Card("a", UnitState.Working, rows: 2), Card("b", UnitState.Working) };
        BandStackResult r = BandStack.Arrange(cards, new HashSet<string> { "a" }, 1, double.PositiveInfinity, Cfg);
        Assert.Equal(new double[] { 0, 140 }, r.CardTops);
        Assert.Equal(new double[] { 100, 120 }, r.RowTops);
        Assert.Equal(240, r.HudTop);
    }

    [Fact]
    public void Collapsed_card_does_not_use_its_rows()
    {
        SessionCard[] cards = { Card("a", UnitState.Working, rows: 2), Card("b", UnitState.Working) };
        BandStackResult r = BandStack.Arrange(cards, None, 1, double.PositiveInfinity, Cfg);
        Assert.Equal(new double[] { 0, 100 }, r.CardTops);
        Assert.Empty(r.RowTops);
    }

    [Fact]
    public void No_cards_leaves_only_the_hud()
    {
        BandStackResult r = BandStack.Arrange(System.Array.Empty<SessionCard>(), None, 1, 500, Cfg);
        Assert.Equal(0, r.VisibleCount);
        Assert.Equal(0, r.HudTop);
        Assert.Equal(24, r.Height);
    }
}
