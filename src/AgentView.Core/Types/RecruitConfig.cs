using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Recruit rules (F5).</summary>
public sealed record RecruitConfig(int PickUntilRosterSize, IReadOnlyList<CostBand> CostBands);
