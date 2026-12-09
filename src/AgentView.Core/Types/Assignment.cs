namespace AgentView.Core.Types;

/// <summary>Assignment result. CharId null = null character; CutAtMs null = credit from the first record.</summary>
public sealed record Assignment(string Sid, string? CharId, long AssignedAtMs, int AssignSeq, long? CutAtMs);
