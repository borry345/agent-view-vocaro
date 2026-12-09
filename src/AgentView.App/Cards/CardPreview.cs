#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using AgentView.Core.Types;
using AgentView.Data;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App.Cards;

/// <summary>
/// Design review only: the card band with made-up sessions. Reads built-in data and touches no save, hook or profile file.
/// agentview.exe --preview-cards shows the band at the bottom right; --preview-cards=all shows every card state.
/// </summary>
internal static class CardPreview
{
    public const string Switch = "--preview-cards";

    public static Window Create(bool gallery)
    {
        var (data, _) = GameDataLoader.Load(Path.Combine(Path.GetTempPath(), "agentview-preview-no-override"));
        var text = new UiText(data.Strings);
        return gallery ? Gallery(text) : Bar(text);
    }

    private static SessionCard Card(string sid, string charId, string badge, string label, bool calling = false,
                                    bool translucent = false, bool isNull = false, params SubagentRow[] rows) =>
        new(CardKind.Session, sid, charId, isNull, UnitState.Working, 0, badge, label, "agentview", null, calling, translucent,
            null, rows, new PortraitRef(charId, "default", isNull));

    private static SubagentRow[] Rows() => new[]
    {
        new SubagentRow("a1", 2, RowDot.Working, "Explore · Grep", false),
        new SubagentRow("a2", 3, RowDot.Working, "general-purpose · Edit", false),
        new SubagentRow("a3", 4, RowDot.Done, "Plan", false),
    };

    private static Window Bar(UiText text)
    {
        var cards = new BandCards(new[]
        {
            Card("s1", "miku", "badge_working", "agentview", rows: Rows()),
            Card("s2", "teto", "badge_asking", "a1b2c3d4", calling: true),
            Card("s3", "rin", "badge_complete", "api-server"),
            Card("s4", "len", "badge_working", "docs-site", rows: Rows().Take(1).ToArray()),
        }, 3, new HudModel(1240, 1, 1, 2, false));

        Window window = Frameless();
        window.Title = "agentview cards preview";
        var expanded = new HashSet<string>(StringComparer.Ordinal);
        void Draw()
        {
            FrameworkElement band = CardBandRenderer.Build(cards, text, expanded, sid =>
            {
                if (!expanded.Remove(sid))
                {
                    expanded.Add(sid);
                }

                Draw();
            });
            Decorate(band, text, window);
            window.Content = band;
        }

        // The bottom edge stays put, so the band grows upwards (F13).
        window.SizeChanged += (_, _) =>
        {
            window.Left = SystemParameters.WorkArea.Right - window.ActualWidth;
            window.Top = SystemParameters.WorkArea.Bottom - window.ActualHeight;
        };
        Draw();
        return window;
    }

    private static Window Gallery(UiText text)
    {
        var all = new[]
        {
            Card("1", "miku", "badge_working", "일하는 중"),
            Card("2", "teto", "badge_asking", "질문", calling: true),
            Card("3", "miku", "badge_permission", "허락", calling: true),
            Card("4", "teto", "badge_humming", "콧노래"),
            Card("5", "miku", "badge_complete", "완료"),
            Card("6", "teto", "badge_bored", "심심"),
            Card("7", "miku", "badge_off_duty", "퇴근", translucent: true),
            Card("8", "teto", "badge_unplugged", "플러그 뽑힘"),
            Card("9", "miku", "badge_error", "오류"),
            Card("10", "teto", "badge_subagent_wait", "하위 대기", rows: Rows()),
            Card("11", "null", "badge_working", "f00dbabe", isNull: true),
            Card("12", "miku", "badge_idle", "휴식", translucent: true),
        };
        var columns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16) };
        for (int i = 0; i < all.Length; i += 4)
        {
            FrameworkElement band = CardBandRenderer.Build(new BandCards(all.Skip(i).Take(4).ToArray(), 0, new HudModel(1240, 0, 0, 0, false)),
                                                           text, new HashSet<string>(), _ => { });
            band.Margin = new Thickness(8);
            columns.Children.Add(band);
        }

        return new Window
        {
            Title = "agentview cards preview",
            Content = columns,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x0F, 0x13)),
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
    }

    private static Window Frameless() => new()
    {
        WindowStyle = WindowStyle.None,
        AllowsTransparency = true,
        Background = Brushes.Transparent,
        Topmost = true,
        ShowInTaskbar = false,
        ShowActivated = false,
        SizeToContent = SizeToContent.WidthAndHeight,
        ResizeMode = ResizeMode.NoResize,
    };

    // Tooltip on the left of each card and the band menu (F13, F22). Menu items do nothing in the preview.
    private static void Decorate(FrameworkElement band, UiText text, Window window)
    {
        foreach (FrameworkElement card in Descendants(band).Where(e => e.Uid == "card"))
        {
            var model = (SessionCard)card.Tag;
            var tip = new StackPanel { Width = 128 };
            tip.Children.Add(new TextBlock { Text = model.Label + " · " + model.FolderLabel, FontWeight = FontWeights.Bold, FontSize = 10.5 });
            tip.Children.Add(new TextBlock { Text = text.Format("ui.card.tooltip.running", ("tool", "Edit")), FontSize = 10.5 });
            if (model.Rows.Count > 0)
            {
                int working = model.Rows.Count(r => r.Dot == RowDot.Working);
                tip.Children.Add(new TextBlock
                {
                    Text = text.Format("ui.card.tooltip.subagents", ("working", working.ToString()), ("total", model.Rows.Count.ToString())),
                    FontSize = 10.5,
                    Foreground = Brushes.DimGray,
                });
            }

            card.ToolTip = new ToolTip { Content = tip, Placement = PlacementMode.Left, MaxWidth = 140, MaxHeight = 70 };

            var menu = new ContextMenu();
            menu.Items.Add(new MenuItem { Header = model.Label, IsEnabled = false });
            if (model.Calling)
            {
                menu.Items.Add(new MenuItem { Header = text.Get("ui.card.menu.reply") });
            }

            menu.Items.Add(new MenuItem { Header = text.Get("ui.card.menu.terminal") });
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = text.Get("ui.card.menu.show_in_dorm") });
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = text.Get("ui.card.menu.tuck") });
            card.ContextMenu = menu;
        }

        // The HUD menu is the way to close the preview.
        var close = new MenuItem { Header = "Close preview" };
        close.Click += (_, _) => window.Close();
        Descendants(band).First(e => e.Uid == "hud").ContextMenu = new ContextMenu { Items = { close } };
    }

    private static IEnumerable<FrameworkElement> Descendants(DependencyObject root)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is FrameworkElement element)
            {
                yield return element;
                foreach (FrameworkElement next in Descendants(element))
                {
                    yield return next;
                }
            }
        }
    }
}
#endif
