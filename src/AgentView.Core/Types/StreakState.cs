namespace AgentView.Core.Types;

/// <summary>Interaction streak window (save streaks[char][action]).</summary>
public sealed record StreakState(long WindowStartMs, int Count);
