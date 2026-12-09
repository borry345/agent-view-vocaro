namespace AgentView.Core.Types;

/// <summary>Band boundaries: v below LowMaxExclusive is low, v at or above HighMinInclusive is high.</summary>
public sealed record MoodBands(double LowMaxExclusive, double HighMinInclusive);
