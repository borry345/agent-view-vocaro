using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>ui.json: sort keys, scales, overlay default, bubble table (N12) and animation fps.</summary>
public sealed record UiConfig(int SchemaVersion, IReadOnlyList<SortKeyDef> SortKeys, string DefaultSort,
                              IReadOnlyList<int> Scales, int DefaultScale, bool OverlayDefault,
                              IReadOnlyDictionary<string, string?> Bubble, int AnimationFps, UiBandDefaults? Band = null, UiPeek? Peek = null, UiDrag? Drag = null,
                              bool ShopFurnitureTab = false, bool ShopDormTab = false)
{
    /// <summary>Card sizes of the summary bar.</summary>
    public BandLayoutConfig Layout => Band is null
        ? throw new System.InvalidOperationException("ui.json has no band section.")
        : new BandLayoutConfig(Band.CardWidth, Band.CardHeight, Band.RowHeight, Band.HudRowHeight, Band.AvatarSize,
                               Band.BadgeSize, Band.OffDutyAlpha, Band.GaugeWidth, Band.GaugeColor);

    /// <summary>Settings written into a new or migrated save.</summary>
    public SaveDefaults SaveDefaults => Band is null
        ? new SaveDefaults()
        : new SaveDefaults(Band.BarScopeDefault, Band.LabelSourceDefault, Band.TooltipDefault);
}
