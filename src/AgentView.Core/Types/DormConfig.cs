using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>dorm.json: grade table.</summary>
public sealed record DormConfig(int SchemaVersion, IReadOnlyList<DormGrade> Grades);
