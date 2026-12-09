namespace AgentView.Core.Types;

/// <summary>Growth rate g(t) = clamp(1 - K ln(1 + t/Tau), GMin, GMax).</summary>
public sealed record GrowthConfig(double K, double TauSimHours, double GMin, double GMax);
