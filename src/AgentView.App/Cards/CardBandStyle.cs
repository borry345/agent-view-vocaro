using System.Windows.Media;

namespace AgentView.App.Cards;

/// <summary>Sizes and colors taken from the approved mockup. The sizes move to ui.json band.* with the data plan.</summary>
internal static class CardBandStyle
{
    public const double BarWidth = 152;
    public const double CardWidth = 132;
    public const double AvatarSize = 70;
    public const double BadgeSize = 24;
    public const double CardGap = 14;
    public const double TranslucentOpacity = 0.45;

    public static readonly Brush Bar = Of("#D91E242E");
    public static readonly Brush Window = Of("#1E242E");
    public static readonly Brush Line = Of("#3A424E");
    public static readonly Brush Text = Of("#E6E9EE");
    public static readonly Brush Dim = Of("#8A93A0");
    public static readonly Brush Panel = Of("#10141A");
    public static readonly Brush Ring = Of("#556070");
    public static readonly Brush Chip = Of("#2D3542");
    public static readonly Brush Call = Of("#FFD34A");
    public static readonly Brush Warn = Of("#FFB84A");
    public static readonly Brush Ok = Of("#5AD08A");
    public static readonly Brush Error = Of("#FF6B6B");
    public static readonly Brush Info = Of("#6CC6FF");
    public static readonly Brush Music = Of("#FF9AD5");
    public static readonly Brush Idle = Of("#C3A6FF");

    private static SolidColorBrush Of(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
