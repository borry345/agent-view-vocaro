namespace AgentView.Core.Types;

/// <summary>Recruit cost for roster size n in [MinN, MaxN] after recruiting.</summary>
public sealed record CostBand(int MinN, int MaxN, long Cost);
