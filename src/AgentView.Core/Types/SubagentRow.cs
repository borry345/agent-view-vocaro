namespace AgentView.Core.Types;

/// <summary>One row of the subagent tree.</summary>
public sealed record SubagentRow(string Aid, int UnitNumber, RowDot Dot, string Label, bool Calling);
