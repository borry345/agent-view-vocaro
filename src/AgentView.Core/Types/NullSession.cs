namespace AgentView.Core.Types;

/// <summary>A session served by the null character (save null_sessions).</summary>
public sealed record NullSession(string Sid, string? Cwd, long StartedAt);
