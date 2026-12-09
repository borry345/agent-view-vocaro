namespace AgentView.Core.Types;

/// <summary>
/// A released assignment when a session goes off duty. RegularCwdKey is the cwd_key whose folder regular is updated
/// (non-null only when the final owner is a real character, SPEC F2); null means no regular update.
/// </summary>
public sealed record Release(string Sid, string? CharId, int AssignSeq, long Ts, string? RegularCwdKey = null);
