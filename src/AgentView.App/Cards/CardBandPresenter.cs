using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AgentView.Core.Control;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App.Cards;

/// <summary>What the band does when the user picks something. The App implements it; tests spy on it.</summary>
internal interface IBandActions
{
    void Reply(string sid, string? aid);

    void OpenTerminal(int pid);

    void ShowInDorm(string charId);

    /// <summary>Gives the session another character.</summary>
    void Assign(string sid, string charId);

    void Tuck(string key);

    void ToggleTree(string sid);
}

/// <summary>User-side band state: settings and what is tucked or expanded. Not part of the game model.</summary>
internal sealed record BandUiState(BarScope Scope, LabelSource Label, IReadOnlySet<string> Tucked, IReadOnlySet<string> Expanded,
                                   double AvailableHeight, bool OnboardingCard, int UnresolvedIssues);

/// <summary>
/// F13·F22: BandModel -> cards (SessionCards.Build) -> drawn band, with each card's tooltip (TooltipModel) and right-click
/// menu (MenuModel). No rule is decided here; the menu items only call <see cref="IBandActions"/>.
/// </summary>
internal static class CardBandPresenter
{
    internal sealed record Built(BandCards Cards, FrameworkElement Element);

    public static Built Build(BandModel model, long nowMs, GameData data, BandUiState ui, UiText text, IBandActions actions)
    {
        ArgumentNullException.ThrowIfNull(model);
        var ctx = new CardContext(ui.Scope, ui.Label, ui.Tucked, ui.OnboardingCard, ui.UnresolvedIssues, data.Badges, null,
                                  ui.AvailableHeight, ui.Expanded, false, text.Get);
        BandCards cards = SessionCards.Build(model, nowMs, data.Ui.Layout, ctx);
        FrameworkElement band = CardBandRenderer.Build(cards, text, ui.Expanded, actions.ToggleTree);
        Dictionary<string, SessionView> sessions = model.Sessions.ToDictionary(s => s.Sid, StringComparer.Ordinal);

        foreach (FrameworkElement card in Descendants(band).Where(e => e.Uid == "card"))
        {
            var model1 = (SessionCard)card.Tag;
            SessionView? session = model1.Sid is { } sid && sessions.TryGetValue(sid, out SessionView? s) ? s : null;
            ToolTip tip = Tooltip(TooltipModel.Build(model1, session, nowMs, text.Get));
            tip.PlacementTarget = card;
            card.ToolTip = tip;
            ToolTipService.SetInitialShowDelay(card, 0);
            ToolTipService.SetShowDuration(card, int.MaxValue);
            if (model1.Calling && model1.Sid is { } callSid)
            {
                // F13: a left click on a calling card opens the response of its longest-waiting request.
                string? callAid = model1.CallAid;
                card.MouseLeftButtonUp += (_, _) => actions.Reply(callSid, callAid);
            }

            card.ContextMenu = Menu(model1, model, text, actions);
        }

        foreach (FrameworkElement row in Descendants(band).Where(e => e.Uid == "subagent_row"))
        {
            WireRow(row, actions);
        }

        return new Built(cards, band);
    }

    /// <summary>F22: a tree row has no menu. Right click = its session's terminal, left click = its own request if it calls.</summary>
    private static void WireRow(FrameworkElement row, IBandActions actions)
    {
        var data = (SubagentRow)row.Tag;
        DependencyObject? node = row;
        while (node is FrameworkElement { Uid: not "card" } element)
        {
            node = element.Parent;
        }

        if (node is not FrameworkElement { Tag: SessionCard card })
        {
            return;
        }

        row.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (card.HostPid is { } pid)
            {
                actions.OpenTerminal(pid);
            }
        };
        row.ContextMenuOpening += (_, e) => e.Handled = true;
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (data.Calling && card.Sid is { } sid)
            {
                actions.Reply(sid, data.Aid);
            }
        };
    }

    private static ToolTip Tooltip(TooltipView view)
    {
        // Mockup .tip: white 140x70 bubble, radius 8, a tail on the right edge; shown at once (no delay).
        var panel = new StackPanel();
        panel.Children.Add(new Border
        {
            BorderBrush = System.Windows.Media.Brushes.LightGray,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new TextBlock { Text = view.Header, FontWeight = FontWeights.Bold, FontSize = 10.5, Foreground = System.Windows.Media.Brushes.Black, TextTrimming = TextTrimming.CharacterEllipsis },
        });
        panel.Children.Add(new TextBlock { Text = view.Body, FontSize = 10.5, Foreground = System.Windows.Media.Brushes.Black, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
        if (view.Footer is { } footer)
        {
            panel.Children.Add(new TextBlock { Text = footer, FontSize = 10.5, Foreground = System.Windows.Media.Brushes.DimGray, Margin = new Thickness(0, 2, 0, 0) });
        }

        var bubble = new Border
        {
            Width = 140,
            Height = 70,
            Background = System.Windows.Media.Brushes.White,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 4, 6, 4),
            ClipToBounds = true,
            Child = panel,
        };
        var tail = new System.Windows.Shapes.Polygon
        {
            Points = new System.Windows.Media.PointCollection { new Point(0, 0), new Point(6, 6), new Point(0, 12) },
            Fill = System.Windows.Media.Brushes.White,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 14, 0, 0),
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(bubble);
        row.Children.Add(tail);
        return new ToolTip
        {
            Content = row,
            Placement = PlacementMode.Left,
            VerticalOffset = 2,
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HasDropShadow = false,
        };
    }

    private static ContextMenu Menu(SessionCard card, BandModel model, UiText text, IBandActions actions)
    {
        CharacterView? ch = model.Characters?.FirstOrDefault(c => c.CharId == card.CharId);
        MenuSpec spec = MenuModel.Build(MenuTarget.From(card), ch, new MenuContext(true, MenuSurface.Band, false));
        var menu = new ContextMenu();
        foreach (MenuGroup group in spec.Groups)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new Separator());
            }

            foreach (Core.Types.MenuItem item in group.Items)
            {
                string header = item.Id == "header" ? Title(card, text) : text.Get(item.LabelKey);
                var entry = new MenuItem { Header = header, Tag = item.Id, IsEnabled = item.Enabled && item.Selectable };
                entry.Click += (_, _) => Run(item.Id, card, actions);
                menu.Items.Add(entry);
            }
        }

        if (card.Sid is { } sid && SwapMenu.Build(model, text, sid, charId => actions.Assign(sid, charId)) is { } swap)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(swap);
        }

        // F22: Enter runs the first live item ("reply" while calling), so it starts focused.
        menu.Opened += (_, _) => menu.Items.OfType<MenuItem>().FirstOrDefault(i => (string)i.Tag == spec.DefaultItemId)?.Focus();
        return DarkMenu.Apply(menu);
    }

    private static string Title(SessionCard card, UiText text)
    {
        string state = text.Get(card.State is { } s ? "state." + Bubbles.StateId(s) : "state.idle");
        string title = card.Label + " · " + state;
        return card.IsNull ? text.Get("null.name") + " " + title : title;
    }

    private static void Run(string id, SessionCard card, IBandActions actions)
    {
        switch (id)
        {
            case "reply" when card.Sid is { } sid:
                actions.Reply(sid, card.CallAid);
                break;
            case "terminal" when card.HostPid is { } pid:
                actions.OpenTerminal(pid);
                break;
            case "show_in_dorm" when card.CharId is { } charId:
                actions.ShowInDorm(charId);
                break;
            case "tuck_away":
                if ((card.IsNull ? card.Sid : card.CharId) is { } key)
                {
                    actions.Tuck(key);
                }

                break;
        }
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
