namespace AgentView.Core.Types;

/// <summary>A character that may receive sessions (roster minus orphans).</summary>
public sealed record AssignableChar(string CharId, int JoinSeq);
