namespace AgentView.Core.Types;

/// <summary>An upgrade in progress (save dorm.upgrade).</summary>
public sealed record DormUpgrade(int ToGrade, long StartedAtMs, long DurationMs);
