using AgentView.Core.Control;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>R50: remaining fraction of the response window; none when there is no request or time is up.</summary>
public sealed class DeadlineGaugeTests
{
    [Fact]
    public void No_deadline_gives_none() => Assert.Null(DeadlineGauge.Fraction(null, 1000, 30));

    [Fact]
    public void Half_the_window_left_is_half()
    {
        Assert.Equal(0.5, DeadlineGauge.Fraction(115_000, 100_000, 30));
    }

    [Fact]
    public void Full_window_is_one_and_never_more()
    {
        Assert.Equal(1.0, DeadlineGauge.Fraction(130_000, 100_000, 30));
        Assert.Equal(1.0, DeadlineGauge.Fraction(500_000, 100_000, 30));
    }

    [Theory]
    [InlineData(100_000L)]
    [InlineData(90_000L)]
    public void Time_up_gives_none(long deadline) => Assert.Null(DeadlineGauge.Fraction(deadline, 100_000, 30));

    [Fact]
    public void Zero_window_gives_none() => Assert.Null(DeadlineGauge.Fraction(110_000, 100_000, 0));
}
