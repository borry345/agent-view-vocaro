namespace AgentView.Core.Types;

/// <summary>A subagent row that has finished but stays in the tree until the turn closes (R39).</summary>
public sealed record DoneSubagentView(string Aid, int UnitNumber, string? AgentType);
