namespace AgentView.Core.Types;

/// <summary>One dorm grade. Upgrade cost/duration are null for grade 1; BodyCapacity null = floor slots (C4).</summary>
public sealed record DormGrade(int Grade, int CharCap, int FloorSlots, int WallSlots, long? UpgradeCost,
                               int? UpgradeDurationMin, int? BodyCapacity);
