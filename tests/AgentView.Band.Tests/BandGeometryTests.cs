using AgentView.Core.Control;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>R52 drag threshold, R55 placement (bottom edge fixed, right edge only), R56 stow decision.</summary>
public sealed class BandGeometryTests
{
    private static readonly Rect Work = new(0, 0, 1920, 1000);

    [Theory]
    [InlineData(3, 4, 5, false)]
    [InlineData(3, 4, 4.9, true)]
    [InlineData(0, 0, 0, false)]
    [InlineData(-6, 8, 9.9, true)]
    public void Drag_threshold_is_a_straight_line_distance(double dx, double dy, double threshold, bool exceeds) =>
        Assert.Equal(exceeds, DragGesture.Exceeds(new PointD(10, 10), new PointD(10 + dx, 10 + dy), threshold));

    [Fact]
    public void Place_puts_the_band_on_the_right_edge_with_the_saved_bottom()
    {
        Rect r = BandPlacement.Place(800, 150, 300, Work);
        Assert.Equal(new Rect(1770, 500, 150, 300), r);
    }

    [Fact]
    public void Place_clamps_a_tall_band_down_so_its_top_stays_on_screen_and_a_low_bottom_up()
    {
        Assert.Equal(new Rect(1770, 0, 150, 900), BandPlacement.Place(300, 150, 900, Work));
        Assert.Equal(new Rect(1770, 700, 150, 300), BandPlacement.Place(5000, 150, 300, Work));
    }

    [Fact]
    public void Place_respects_a_work_area_that_does_not_start_at_zero()
    {
        var second = new Rect(-1920, 40, 1920, 1000);
        Assert.Equal(new Rect(-150, 740, 150, 300), BandPlacement.Place(1040, 150, 300, second));
    }

    [Fact]
    public void Default_bottom_is_the_work_area_bottom() => Assert.Equal(1040, BandPlacement.DefaultBottom(new Rect(0, 40, 1920, 1000)));

    [Theory]
    [InlineData(false, false, false, false, 20, 5, StowAction.Stow)]
    [InlineData(false, false, false, false, -20, 5, StowAction.None)]
    [InlineData(false, false, false, false, 5, 20, StowAction.Move)]
    [InlineData(false, true, false, false, 5, 20, StowAction.None)]
    [InlineData(false, false, false, false, 10, 10, StowAction.Move)]
    [InlineData(false, true, false, false, 20, 5, StowAction.Stow)]
    [InlineData(false, false, false, true, 0, 0, StowAction.None)]
    [InlineData(true, false, false, true, 0, 0, StowAction.Unstow)]
    [InlineData(true, false, false, false, -20, 5, StowAction.Unstow)]
    [InlineData(true, false, false, false, 20, 5, StowAction.None)]
    [InlineData(true, false, false, false, 5, 20, StowAction.Move)]
    [InlineData(true, true, false, false, 5, 20, StowAction.None)]
    [InlineData(true, false, true, false, -20, 5, StowAction.Unstow)]
    [InlineData(true, false, true, false, 5, 20, StowAction.None)]
    [InlineData(true, false, true, true, 0, 0, StowAction.None)]
    public void Stow_decision_by_axis(bool stowed, bool locked, bool onPeek, bool click, double dx, double dy, StowAction expected) =>
        Assert.Equal(expected, BandStow.Decide(new BandStowInput(stowed, locked, onPeek, click, dx, dy)));
}
