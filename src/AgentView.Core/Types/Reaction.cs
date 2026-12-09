namespace AgentView.Core.Types;

/// <summary>Reaction of a character to an interaction: dialogue line key and pose key.</summary>
public sealed record Reaction(ReactionKind Kind, string LineKey, string PoseKey);
