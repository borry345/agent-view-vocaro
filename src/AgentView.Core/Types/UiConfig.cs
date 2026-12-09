using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>ui.json: sort keys, scales, overlay default, bubble table (N12) and animation fps.</summary>
public sealed record UiConfig(int SchemaVersion, IReadOnlyList<SortKeyDef> SortKeys, string DefaultSort,
                              IReadOnlyList<int> Scales, int DefaultScale, bool OverlayDefault,
                              IReadOnlyDictionary<string, string?> Bubble, int AnimationFps);
