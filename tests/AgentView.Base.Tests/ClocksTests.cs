using AgentView.Core.Time;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class ClocksTests
{
    private const long Hour = 60L * 60 * 1000;
    private const long T0 = TestSupport.FixedWallMs;

    [Fact]
    public void GameDay_BoundaryAt12Hours_AndNeverDecreases_TA19_1()
    {
        var clocks = new Clocks(T0);

        Assert.Equal(1, clocks.GameDay(T0));
        Assert.Equal(1, clocks.GameDay(T0 + (12 * Hour) - 1));
        Assert.Equal(2, clocks.GameDay(T0 + (12 * Hour)));

        // Clock turned back one day: the displayed day does not go down.
        Assert.Equal(2, clocks.GameDay(T0 + (12 * Hour) - (24 * Hour)));
        Assert.Equal(2, clocks.LastGameDay);
    }

    [Fact]
    public void GameDay_StartsFromSavedLastGameDay()
    {
        var clocks = new Clocks(T0, lastGameDay: 5);
        Assert.Equal(5, clocks.GameDay(T0));
    }

    [Fact]
    public void Tick_WallBackwardsTenSeconds_SimIsZero_TA19_2()
    {
        var clocks = new Clocks(T0);
        clocks.Tick(T0, 1_000);

        TickDelta backwards = clocks.Tick(T0 - 10_000, 2_000);
        Assert.Equal(0, backwards.SimMs);
        Assert.False(backwards.Gap);

        TickDelta normal = clocks.Tick(T0 - 9_000, 3_000);
        Assert.Equal(1_000, normal.SimMs);
    }

    [Fact]
    public void Tick_OneSecondBoth_SimIs1000_TA19_2()
    {
        var clocks = new Clocks(T0);
        clocks.Tick(T0, 0);
        Assert.Equal(1_000, clocks.Tick(T0 + 1_000, 1_000).SimMs);
    }

    [Fact]
    public void Tick_FirstTickProducesNoSimTime()
    {
        var clocks = new Clocks(T0);
        TickDelta first = clocks.Tick(T0, 0);
        Assert.Equal(0, first.SimMs);
        Assert.Equal(T0, first.WallMs);
    }

    [Fact]
    public void Tick_DeltaAboveGapThreshold_IsGapWithZeroSim_TA18_5()
    {
        var clocks = new Clocks(T0);
        clocks.Tick(T0, 0);

        TickDelta atThreshold = clocks.Tick(T0 + 180_000, 180_000);
        Assert.Equal(180_000, atThreshold.SimMs);
        Assert.False(atThreshold.Gap);

        TickDelta wallGap = clocks.Tick(T0 + 180_000 + 180_001, 180_000 + 1_000);
        Assert.Equal(0, wallGap.SimMs);
        Assert.True(wallGap.Gap);

        TickDelta monoGap = clocks.Tick(T0 + 180_000 + 180_001 + 1_000, 180_000 + 1_000 + 180_001);
        Assert.Equal(0, monoGap.SimMs);
        Assert.True(monoGap.Gap);
    }

    [Fact]
    public void Tick_UsesSmallerOfMonoAndWall()
    {
        var clocks = new Clocks(T0);
        clocks.Tick(T0, 0);
        Assert.Equal(400, clocks.Tick(T0 + 1_000, 400).SimMs);
        Assert.Equal(300, clocks.Tick(T0 + 1_300, 1_400).SimMs);
    }

    [Fact]
    public void Rebase_SkipsTimeWithoutSim()
    {
        var clocks = new Clocks(T0);
        clocks.Tick(T0, 0);
        clocks.Rebase(T0 + Hour, Hour);
        Assert.Equal(500, clocks.Tick(T0 + Hour + 500, Hour + 500).SimMs);
    }

    [Fact]
    public void ClampFuture_FutureStoredTimeBecomesNow_TA19_3()
    {
        Assert.Equal(T0, Clocks.ClampFuture(T0 + 6 * Hour, T0));
        Assert.Equal(T0 - 1, Clocks.ClampFuture(T0 - 1, T0));
    }

    [Fact]
    public void Elapsed_NegativeIsZero()
    {
        Assert.Equal(0, Clocks.Elapsed(T0, T0 + 1));
        Assert.Equal(5, Clocks.Elapsed(T0 + 5, T0));
    }
}
