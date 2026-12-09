using System;
using AgentView.Core.Numerics;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class SaturatingMathTests
{
    [Fact]
    public void Add_BalanceNearMax_SaturatesWithoutException_TA3_11()
    {
        long result = SaturatingMath.Add(long.MaxValue - 5, 10, out bool saturated);
        Assert.Equal(long.MaxValue, result);
        Assert.True(saturated);

        long again = SaturatingMath.Add(result, 10, out bool saturatedAgain);
        Assert.Equal(long.MaxValue, again);
        Assert.True(saturatedAgain);
    }

    [Fact]
    public void Add_ExactlyMax_IsNotSaturated()
    {
        Assert.Equal(long.MaxValue, SaturatingMath.Add(long.MaxValue - 5, 5, out bool saturated));
        Assert.False(saturated);
    }

    [Fact]
    public void Add_SmallValues_Adds()
    {
        Assert.Equal(3, SaturatingMath.Add(1, 2, out bool saturated));
        Assert.False(saturated);
    }

    [Fact]
    public void Multiply_UsageAtMax_Saturates_TA3_11()
    {
        Assert.Equal(long.MaxValue, SaturatingMath.Multiply(long.MaxValue, 1000, out bool saturated));
        Assert.True(saturated);
        Assert.Equal(long.MaxValue, SaturatingMath.Multiply(long.MaxValue, 1, out bool exact));
        Assert.False(exact);
    }

    [Fact]
    public void Multiply_Zero_IsZero()
    {
        Assert.Equal(0, SaturatingMath.Multiply(0, long.MaxValue, out bool saturated));
        Assert.False(saturated);
        Assert.Equal(6, SaturatingMath.Multiply(2, 3, out _));
    }

    [Fact]
    public void NegativeInput_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SaturatingMath.Add(-1, 1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaturatingMath.Multiply(1, -1, out _));
    }
}
