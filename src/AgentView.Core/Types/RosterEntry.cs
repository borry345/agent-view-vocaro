namespace AgentView.Core.Types;

/// <summary>Runtime roster member view; IsOrphan is runtime-only (R14).</summary>
public sealed record RosterEntry(string CharId, int JoinSeq, long JoinedAt, string SkinId, string? DisplayName, bool IsOrphan);
