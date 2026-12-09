namespace AgentView.Core.Types;

/// <summary>A request waiting for the user's decision (L2); Summary and Ask are the shown content.</summary>
public sealed record PendingDecision(string ReqId, string Sid, string? Aid, string Kind, string Tool, string? Summary, AskContent? Ask,
                                     long DeadlineMs);
