using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using AgentView.Core.Types;

namespace AgentView.App.Cards;

/// <summary>Builds the vertical card band (F13): cards from top to bottom, HUD last. Element Uids name the parts.</summary>
internal static class CardBandRenderer
{
    public static FrameworkElement Build(BandCards cards, UiText text, IReadOnlySet<string> expandedSids, Action<string> toggle)
    {
        var stack = new StackPanel { Uid = "stack" };
        foreach (SessionCard card in cards.Visible)
        {
            stack.Children.Add(Card(card, expandedSids, toggle));
        }

        stack.Children.Add(Hud(cards, text));
        return new Border
        {
            Width = CardBandStyle.BarWidth,
            Background = CardBandStyle.Bar,
            BorderBrush = CardBandStyle.Line,
            BorderThickness = new Thickness(1, 1, 0, 1),
            CornerRadius = new CornerRadius(10, 0, 0, 10),
            Padding = new Thickness(8, 14, 8, 8),
            Child = stack,
        };
    }

    private static FrameworkElement Card(SessionCard card, IReadOnlySet<string> expandedSids, Action<string> toggle)
    {
        var panel = new StackPanel
        {
            Uid = "card",
            Tag = card,
            Width = CardBandStyle.CardWidth,
            Margin = new Thickness(0, 0, 0, CardBandStyle.CardGap),
            Opacity = card.Translucent ? CardBandStyle.TranslucentOpacity : 1.0,
            Background = Brushes.Transparent,
        };
        panel.Children.Add(Avatar(card));
        panel.Children.Add(new TextBlock
        {
            Uid = "label",
            Text = card.Label,
            Foreground = CardBandStyle.Text,
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0),
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        if (card.Rows.Count > 0 && card.Sid is string sid)
        {
            bool open = expandedSids.Contains(sid);
            var glyph = new TextBlock
            {
                Text = open ? "▲" : "▼",
                FontSize = 11,
                Foreground = CardBandStyle.Dim,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var arrow = new Border { Uid = "tree_toggle", Height = 16, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = glyph };
            arrow.MouseEnter += (_, _) => glyph.Foreground = CardBandStyle.Text;
            arrow.MouseLeave += (_, _) => glyph.Foreground = CardBandStyle.Dim;
            arrow.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                toggle(sid);
            };
            panel.Children.Add(arrow);
            if (open)
            {
                panel.Children.Add(Tree(card.Rows));
            }
        }
        else
        {
            // The mockup keeps the toggle row's height on every card so the cards line up.
            panel.Children.Add(new Border { Height = 16, IsHitTestVisible = false });
        }

        return panel;
    }

    private static FrameworkElement Avatar(SessionCard card)
    {
        var area = new Grid
        {
            Width = CardBandStyle.AvatarSize,
            Height = CardBandStyle.AvatarSize,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        // Placeholder portrait: a disc with the character's initial. A null character is gray without one.
        var disc = new Ellipse
        {
            Uid = "portrait",
            Fill = Portrait(card.Portrait, card.BadgeKey == "badge_unplugged"),
            Stroke = card.Calling ? CardBandStyle.Call : card.BadgeKey == "badge_error" ? CardBandStyle.Error : CardBandStyle.Ring,
            StrokeThickness = 2,
        };
        if (card.Calling)
        {
            disc.Effect = new DropShadowEffect { Color = Color.FromRgb(0xFF, 0xD3, 0x4A), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
        }

        area.Children.Add(disc);
        if (card.Calling)
        {
            area.Children.Add(new Border { Uid = "call_highlight", IsHitTestVisible = false });
        }

        if (PortraitImages.For(card.Portrait.CharId, true, card.Portrait.SkinId) is null)
        {
            area.Children.Add(new Path
            {
                Data = Geometry.Parse("M35,16 A12,12 0 1 1 34.99,16 Z M11,62 C11,46 21,42 35,42 C49,42 59,46 59,62 Z"),
                Fill = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
                IsHitTestVisible = false,
            });
        }

        area.Children.Add(new Border
        {
            Uid = "status_badge",
            Tag = card.BadgeKey,
            MinWidth = CardBandStyle.BadgeSize,
            Height = CardBandStyle.BadgeSize,
            Padding = new Thickness(3, 0, 3, 0),
            CornerRadius = new CornerRadius(5),
            Background = CardBandStyle.Panel,
            BorderBrush = card.Calling ? CardBandStyle.Call : CardBandStyle.Ring,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -6, 0, 0),
            Child = BadgeIcons.Create(card.BadgeKey),
        });
        return area;
    }

    /// <summary>The portrait of a card or the peek alert: the review image, else the temporary color disc (gray for a null character).</summary>
    internal static Brush Portrait(PortraitRef portrait, bool unplugged)
    {
        bool gray = portrait.GrayTint || unplugged;
        return PortraitImages.For(portrait.CharId, gray, portrait.SkinId) ?? (gray ? CardBandStyle.Ring : PortraitFill(portrait.CharId));
    }

    internal static Brush PortraitFill(string? charId)
    {
        int hash = 0;
        foreach (char c in charId ?? string.Empty)
        {
            hash = unchecked((hash * 31) + c);
        }

        Color[] palette = { Color.FromRgb(0x2F, 0x8F, 0x9D), Color.FromRgb(0xB0, 0x6A, 0x3B), Color.FromRgb(0x7A, 0x5C, 0xA8), Color.FromRgb(0x4C, 0x7D, 0x4F) };
        return new SolidColorBrush(palette[(int)((uint)hash % palette.Length)]);
    }

    private static FrameworkElement Tree(IReadOnlyList<SubagentRow> rows)
    {
        var list = new StackPanel();
        foreach (SubagentRow row in rows)
        {
            (string mark, Brush color) = row.Dot switch
            {
                RowDot.Done => ("✓", CardBandStyle.Ok),
                RowDot.Calling => ("!", CardBandStyle.Call),
                RowDot.Error => ("✕", CardBandStyle.Error),
                _ => ("●", CardBandStyle.Info),
            };
            var line = new DockPanel { Uid = "subagent_row", Tag = row, Background = Brushes.Transparent, Margin = new Thickness(0, 1, 0, 1) };
            line.Children.Add(new TextBlock { Text = mark, Foreground = color, FontSize = 10, Width = 14 });
            line.Children.Add(new TextBlock
            {
                Uid = "row_label",
                Text = row.Label,
                Foreground = CardBandStyle.Text,
                FontSize = 10.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            list.Children.Add(line);
        }

        return new Border
        {
            Uid = "subagent_tree",
            Background = CardBandStyle.Panel,
            BorderBrush = CardBandStyle.Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 3, 6, 3),
            Child = list,
        };
    }

    private static FrameworkElement Hud(BandCards cards, UiText text)
    {
        HudModel hud = cards.Hud;
        var line = new WrapPanel { Uid = "hud_line", HorizontalAlignment = HorizontalAlignment.Center };
        if (hud.WarningCount > 0)
        {
            line.Children.Add(Chip("app_warning", "⚠ " + Number(hud.WarningCount), CardBandStyle.Warn));
        }

        line.Children.Add(Chip("balance", text.Format("ui.card.hud.balance", ("balance", hud.Balance.ToString("N0", CultureInfo.InvariantCulture))), CardBandStyle.Text));
        if (hud.CallingCount > 0)
        {
            line.Children.Add(Chip("calls", text.Format("ui.card.hud.calls", ("count", Number(hud.CallingCount))), CardBandStyle.Call));
        }

        if (hud.TuckedCount > 0)
        {
            line.Children.Add(Chip("tucked_chip", "◂" + Number(hud.TuckedCount), CardBandStyle.Text));
        }

        if (cards.OverflowCount > 0)
        {
            line.Children.Add(Chip("overflow_chip", "+" + Number(cards.OverflowCount), CardBandStyle.Text));
        }

        return new Border
        {
            Uid = "hud",
            BorderBrush = CardBandStyle.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 6, 0, 0),
            Background = Brushes.Transparent,
            Child = line,
        };
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static Border Chip(string uid, string value, Brush color) => new()
    {
        Uid = uid,
        Background = CardBandStyle.Chip,
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(7, 1, 7, 1),
        Margin = new Thickness(2),
        Child = new TextBlock { Text = value, Foreground = color, FontSize = 12 },
    };
}
