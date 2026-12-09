using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>poses.json: required pose keys, fallback chain and state/action/reaction pose keys.</summary>
public sealed record PosesConfig(int SchemaVersion, IReadOnlyList<string> Required, IReadOnlyDictionary<string, string> Fallback,
                                 IReadOnlyDictionary<string, string> States, IReadOnlyDictionary<string, string> Actions,
                                 IReadOnlyDictionary<string, string> Reactions);
