namespace AgentView.Core.Control;

/// <summary>R50: remaining time of a pending decision as a fraction of the response window.</summary>
public static class DeadlineGauge
{
    /// <summary>0..1 of the window left; null when there is no deadline, time is up, or the window is not positive.</summary>
    public static double? Fraction(long? deadlineMs, long nowMs, int windowSec)
    {
        if (deadlineMs is not { } d || windowSec <= 0 || nowMs >= d)
        {
            return null;
        }

        return System.Math.Min(1.0, (d - nowMs) / (windowSec * 1000.0));
    }
}
