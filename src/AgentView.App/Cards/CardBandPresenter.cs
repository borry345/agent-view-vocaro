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
            if (model1.Calling && model1.Sid is { } callSid)
            {
                // F13: a left click on a calling card opens the response of its longest-waiting request.
                string? callAid = model1.CallAid;
                card.MouseLeftButtonUp += (_, _) => actions.Reply(callSid, callAid);
            }

            card.ContextMenu = Menu(model1, model, text, actions);
        }

        return new Built(cards, band);
    }

    private static ToolTip Tooltip(TooltipView view)
    {
        var panel = new StackPanel { Width = 128 };
        panel.Children.Add(new TextBlock { Text = view.Header, FontWeight = FontWeights.Bold, FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis });
        panel.Children.Add(new TextBlock { Text = view.Body, FontSize = 10.5, TextWrapping = TextWrapping.Wrap });
        if (view.Footer is { } footer)
        {
            panel.Children.Add(new TextBlock { Text = footer, FontSize = 10.5, Foreground = System.Windows.Media.Brushes.DimGray });
        }

        return new ToolTip { Content = panel, Placement = PlacementMode.Left, MaxWidth = 140, MaxHeight = 70 };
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
                string header = item.Id == "header" ? card.Label : text.Get(item.LabelKey);
                var entry = new MenuItem { Header = header, Tag = item.Id, IsEnabled = item.Enabled && item.Selectable };
                entry.Click += (_, _) => Run(item.Id, card, actions);
                menu.Items.Add(entry);
            }
        }

        return menu;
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
