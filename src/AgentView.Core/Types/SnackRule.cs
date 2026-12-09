namespace AgentView.Core.Types;

/// <summary>Snack is full from the FullAt-th action in a window.</summary>
public sealed record SnackRule(int FullAt);
