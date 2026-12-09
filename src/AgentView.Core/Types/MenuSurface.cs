namespace AgentView.Core.Types;

/// <summary>Where a menu opens: the summary band, the dorm window or the desktop.</summary>
public enum MenuSurface
{
    /// <summary>A card of the summary band.</summary>
    Band,

    /// <summary>A body in the dorm window.</summary>
    Dorm,

    /// <summary>A body on the desktop.</summary>
    Desktop,
}
