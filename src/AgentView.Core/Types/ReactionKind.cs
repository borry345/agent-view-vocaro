namespace AgentView.Core.Types;

/// <summary>Reaction kinds of targeted interactions (data spelling is snake_case).</summary>
public enum ReactionKind
{
    Normal,
    Like,
    Refuse,
    Full,
    SpecialLike,
    SpecialRefuse,
    Invalid,
}
