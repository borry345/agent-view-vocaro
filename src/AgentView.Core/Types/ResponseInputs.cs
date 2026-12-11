namespace AgentView.Core.Types;

/// <summary>What the App picks for (sid, aid) before building the response window.</summary>
public sealed record ResponseInputs(string? DisplayName, long SessionTokens, AskContent? Ask, PendingDecision? Pending, string? PendingTool,
                                    bool L2Available, UnitStateView? Requester = null, string? Summary = null);
