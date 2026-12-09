namespace AgentView.Core.Types;

/// <summary>Weights of the four top-level usage keys (R2).</summary>
public sealed record TokenWeights(int InputTokens, int OutputTokens, int CacheCreationInputTokens, int CacheReadInputTokens);
