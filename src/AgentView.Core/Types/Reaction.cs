using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Reaction of a character to an interaction: the emotes it shows one after another (may be none) and pose key.</summary>
public sealed record Reaction(ReactionKind Kind, IReadOnlyList<string> Icons, string PoseKey);
