namespace AgentView.Core.Types;

/// <summary>Weighted token increase for one message id (Total = weighted sum increase).</summary>
public sealed record TokenDelta(string Sid, string? Aid, string MsgId, long Ts, long Total);
