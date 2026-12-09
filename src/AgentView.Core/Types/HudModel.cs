namespace AgentView.Core.Types;

/// <summary>Bottom HUD of the summary bar.</summary>
public sealed record HudModel(long Balance, int CallingCount, int WarningCount, int TuckedCount, bool Locked);
