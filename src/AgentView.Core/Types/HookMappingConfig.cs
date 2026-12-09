using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>hook_mapping.json: hook event to state action rules (data part of R1).</summary>
public sealed record HookMappingConfig(int SchemaVersion, IReadOnlyList<HookRule> Rules, bool HeadlessTurnEndFallback,
                                       IReadOnlyList<string> IgnoredSessionIds);
