namespace AgentView.Core.Time;

/// <summary>Source of wall (UTC epoch ms) and monotonic (ms) time; tests inject fakes (R6).</summary>
public interface IClockSource
{
    /// <summary>Wall clock as UTC epoch milliseconds.</summary>
    long WallMs();

    /// <summary>Monotonic clock in milliseconds.</summary>
    long MonoMs();
}
