using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>affection.json: stages and growth numbers (F9).</summary>
public sealed record AffectionConfig(int SchemaVersion, double Initial, IReadOnlyList<double> StageThresholds, double Max,
                                     double RatePerSimHour, GrowthConfig Growth, AffectionGains Gains, int PetHighStageMin);
