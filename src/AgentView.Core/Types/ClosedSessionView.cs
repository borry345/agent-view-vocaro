namespace AgentView.Core.Types;

/// <summary>
/// A session that just went off duty, for the off-duty overlay (F13). The Engine keeps it only for
/// timing.off_duty_overlay_min; it is not persisted in the save.
/// </summary>
public sealed record ClosedSessionView(string Sid, string? CharId, string? Cwd, long ClosedAtMs);
