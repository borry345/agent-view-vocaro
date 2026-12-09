namespace AgentView.Core.Time;

/// <summary>Result of one Clocks.Tick: wall time, simulation increment and whether the tick was a gap.</summary>
public sealed record TickDelta(long WallMs, long SimMs, bool Gap);
