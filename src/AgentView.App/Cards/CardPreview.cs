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
        return gallery ? Gallery(text) : Bar(data, text);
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

    private sealed class PreviewActions : IBandActions
    {
        public Action<string>? Toggle { get; set; }

        public void Reply(string sid, string? aid) { }

        public void OpenTerminal(int pid) { }

        public void ShowInDorm(string charId) { }

        public void Assign(string sid, string charId) { }

        public void Tuck(string key) { }

        public void ToggleTree(string sid) => Toggle?.Invoke(sid);
    }

    private static SessionView Live(string sid, string cwd, UnitState state, string? tool = null, bool wait = false, int? pid = null,
                                    params (string Aid, int N, UnitState State, string Type)[] subs)
    {
        var units = new List<UnitStateView> { new(sid, null, 1, state, 0, null, 0, null, false, tool) };
        units.AddRange(subs.Select(s => new UnitStateView(sid, s.Aid, s.N, s.State, 0, null, 0, null, false, null, s.Type)));
        return new SessionView(sid, cwd, state, 0, units, false, state, pid, wait, false, null, null);
    }

    // The same path the live band takes: BandModel -> SessionCards -> CardBandRenderer (+ tooltip and menu).
    private static Window Bar(GameData data, UiText text)
    {
        var sessions = new[]
        {
            Live("s1", @"C:\work\agentview", UnitState.Working, "Edit", true, 4242,
                 ("a1", 2, UnitState.Working, "Explore"), ("a2", 3, UnitState.Working, "general-purpose")),
            Live("s2", @"C:\work\a1b2c3d4", UnitState.Asking, pid: 4343),
            Live("s3", @"C:\work\api-server", UnitState.Bored),
            Live("s4", @"C:\work\docs-site", UnitState.Working, "Grep"),
        };
        string[] chars = { "hatsune_miku", "kasane_teto", "kagamine_rin", "kagamine_len" };
        var model = new BandModel(1240, 1, 0, chars.Select((c, i) => new RosterEntry(c, i + 1, 0, "default", null, false)).ToList(),
                                  sessions, sessions.Select((s, i) => new Assignment(s.Sid, chars[i], 0, i + 1, null)).ToList(),
                                  new List<string>(), "favorite_affection", null, null,
                                  Effects: new[] { new SessionEffect("s3", new CardEffect("complete", 0, long.MaxValue, 0)) });

        Window window = Frameless();
        window.Title = "agentview cards preview";
        var expanded = new HashSet<string>(StringComparer.Ordinal);
        var actions = new PreviewActions();
        var clock = new AgentView.Core.Time.SystemClock();
        void Draw()
        {
            var ui = new BandUiState(BarScope.SessionsOnly, LabelSource.Folder, new HashSet<string>(), expanded,
                                     SystemParameters.WorkArea.Height - 40, false, 0);
            FrameworkElement band = CardBandPresenter.Build(model, clock.WallMs(), data, ui, text, actions).Element;
            // The HUD menu is the way to close the preview.
            var close = new MenuItem { Header = "Close preview" };
            close.Click += (_, _) => window.Close();
            Descendants(band).First(e => e.Uid == "hud").ContextMenu = new ContextMenu { Items = { close } };
            window.Content = band;
        }

        actions.Toggle = sid =>
        {
            if (!expanded.Remove(sid))
            {
                expanded.Add(sid);
            }

            Draw();
        };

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
            Card("1", "hatsune_miku", "badge_working", "일하는 중"),
            Card("2", "kasane_teto", "badge_asking", "질문", calling: true),
            Card("3", "hatsune_miku", "badge_permission", "허락", calling: true),
            Card("4", "kasane_teto", "badge_humming", "콧노래"),
            Card("5", "hatsune_miku", "badge_complete", "완료"),
            Card("6", "kasane_teto", "badge_bored", "심심"),
            Card("7", "hatsune_miku", "badge_off_duty", "퇴근", translucent: true),
            Card("8", "kasane_teto", "badge_unplugged", "플러그 뽑힘"),
            Card("9", "hatsune_miku", "badge_error", "오류"),
            Card("10", "kasane_teto", "badge_subagent_wait", "하위 대기", rows: Rows()),
            Card("11", "null", "badge_working", "f00dbabe", isNull: true),
            Card("12", "hatsune_miku", "badge_idle", "휴식", translucent: true),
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
