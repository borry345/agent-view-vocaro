namespace AgentView.Core.Types;

/// <summary>Read-only view of one unit (main = Aid null). CharId is filled by the Engine when known (provisional).</summary>
public sealed record UnitStateView(string Sid, string? Aid, int UnitNumber, UnitState State, long LastTs, string? CharId,
                                long StateSinceTs = 0, string? PendingTool = null, bool Error = false,
                                string? CurrentTool = null, string? AgentType = null);
