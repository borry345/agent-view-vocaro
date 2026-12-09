using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>badges.json: status badge rules in priority order and the subagent row dot keys.</summary>
public sealed record BadgesConfig(int SchemaVersion, IReadOnlyList<BadgeRule> Rules, IReadOnlyDictionary<string, string> Dots);
