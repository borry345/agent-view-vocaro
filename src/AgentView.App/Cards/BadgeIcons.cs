using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AgentView.App.Cards;

/// <summary>Placeholder drawings of the eleven status badges until the assets/ui images exist.</summary>
internal static class BadgeIcons
{
    private const string Clock = "M8,2 A6,6 0 1 1 7.99,2 Z M8,5 L8,8 L11,10";
    private const string Plug = "M5,1 L5,5 M11,1 L11,5 M3,5 L13,5 L13,8 A5,5 0 0 1 3,8 Z M8,13 L8,15";
    private const string Moon = "M10,2 A6.5,6.5 0 1 0 14,11 A5,5 0 0 1 10,2 Z";

    public static FrameworkElement Create(string badgeKey) => badgeKey switch
    {
        "badge_working" => Glyph("•••", CardBandStyle.Text),
        "badge_subagent_wait" => Glyph("••▾", CardBandStyle.Text),
        "badge_asking" => Glyph("?", CardBandStyle.Info),
        "badge_permission" => Glyph("!", CardBandStyle.Call),
        "badge_humming" => Glyph("♪", CardBandStyle.Music),
        "badge_complete" => Glyph("✓", CardBandStyle.Ok),
        "badge_bored" => Draw(Clock, CardBandStyle.Idle),
        "badge_off_duty" => Draw(Clock, CardBandStyle.Idle),
        "badge_unplugged" => Draw(Plug, CardBandStyle.Error),
        "badge_error" => Glyph("✕", CardBandStyle.Error),
        "badge_idle" => Draw(Moon, CardBandStyle.Idle),
        _ => Glyph("·", CardBandStyle.Dim),
    };

    private static TextBlock Glyph(string text, Brush brush) => new()
    {
        Text = text,
        Foreground = brush,
        FontWeight = FontWeights.Bold,
        FontSize = 13,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Path Draw(string data, Brush brush) => new()
    {
        Data = Geometry.Parse(data),
        Stroke = brush,
        StrokeThickness = 1.6,
        Width = 16,
        Height = 16,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };
}
