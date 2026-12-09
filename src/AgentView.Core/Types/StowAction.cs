namespace AgentView.Core.Types;

/// <summary>What a drag on the band, the stow handle or the peek alert does (R56).</summary>
public enum StowAction
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Slide the band away to the right edge.</summary>
    Stow,

    /// <summary>Bring the band back.</summary>
    Unstow,

    /// <summary>Move up or down.</summary>
    Move,
}
