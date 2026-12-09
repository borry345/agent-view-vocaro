using System;

namespace AgentView.Core.Time;

/// <summary>The only place that reads OS time (R6, F15 static check allow list).</summary>
public sealed class SystemClock : IClockSource
{
    /// <summary>UTC epoch milliseconds.</summary>
    public long WallMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>Environment.TickCount64 in milliseconds (F19).</summary>
    public long MonoMs() => Environment.TickCount64;
}
