namespace AgentView.Core.Types;

/// <summary>Timed badge effect.</summary>
public sealed record CardEffect(string Kind, long StartMs, long UntilMs, long BaseStateSinceMs);
