using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>chatter.json: interval range [min, max] in seconds and lines.</summary>
public sealed record ChatterConfig(int SchemaVersion, IReadOnlyList<int> IntervalSec, IReadOnlyList<ChatterLine> Lines);
