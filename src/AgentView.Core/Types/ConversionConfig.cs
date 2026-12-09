namespace AgentView.Core.Types;

/// <summary>Token to currency conversion (F3).</summary>
public sealed record ConversionConfig(long TokensPerUnit, TokenWeights Weights);
