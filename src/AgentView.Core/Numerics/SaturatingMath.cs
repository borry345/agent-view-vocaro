using System;

namespace AgentView.Core.Numerics;

/// <summary>Saturating currency arithmetic: results stop at long.MaxValue instead of overflowing (PM decision, 5th revision E).</summary>
public static class SaturatingMath
{
    /// <summary>a + b for non-negative inputs; returns long.MaxValue with saturated = true on overflow.</summary>
    public static long Add(long a, long b, out bool saturated)
    {
        RequireNonNegative(a, nameof(a));
        RequireNonNegative(b, nameof(b));
        if (a > long.MaxValue - b)
        {
            saturated = true;
            return long.MaxValue;
        }

        saturated = false;
        return a + b;
    }

    /// <summary>a * b for non-negative inputs; returns long.MaxValue with saturated = true on overflow.</summary>
    public static long Multiply(long a, long b, out bool saturated)
    {
        RequireNonNegative(a, nameof(a));
        RequireNonNegative(b, nameof(b));
        saturated = false;
        if (a == 0 || b == 0)
        {
            return 0;
        }

        if (a > long.MaxValue / b)
        {
            saturated = true;
            return long.MaxValue;
        }

        return a * b;
    }

    private static void RequireNonNegative(long value, string name)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Saturating arithmetic expects non-negative inputs.");
        }
    }
}
