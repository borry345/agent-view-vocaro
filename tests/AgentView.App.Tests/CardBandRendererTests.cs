using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using AgentView.App.Cards;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>F13 summary bar: card composition, subagent tree and HUD of the vertical card band.</summary>
public sealed class CardBandRendererTests
{
    private static readonly string[] BadgeKeys =
    {
        "badge_working", "badge_subagent_wait", "badge_asking", "badge_permission", "badge_humming", "badge_complete",
        "badge_bored", "badge_off_duty", "badge_unplugged", "badge_error", "badge_idle",
    };

    private static void Sta(Action<UiText> body)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var (data, _) = GameDataLoader.Load(Path.Combine(Path.GetTempPath(), "agentview-no-override"));
                body(new UiText(data.Strings));
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static SessionCard Card(string sid, string badge = "badge_working", string label = "demo", bool translucent = false,
                                    bool calling = false, params SubagentRow[] rows) =>
        new(CardKind.Session, sid, "hatsune_miku", false, UnitState.Working, 0, badge, label, "demo", null, calling, translucent, null,
            rows, new PortraitRef("hatsune_miku", "default", false));

    private static BandCards Cards(int overflow, HudModel hud, params SessionCard[] cards) => new(cards, overflow, hud);

    private static IEnumerable<FrameworkElement> Walk(DependencyObject root)
    {
        if (root is FrameworkElement element)
        {
            yield return element;
        }

        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject next)
            {
                foreach (FrameworkElement found in Walk(next))
                {
                    yield return found;
                }
            }
        }
    }

    private static List<FrameworkElement> All(FrameworkElement root, string uid) =>
        Walk(root).Where(e => e.Uid == uid && e.Visibility == Visibility.Visible).ToList();

    private static string[] Texts(FrameworkElement root) =>
        Walk(root).OfType<TextBlock>().Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text).ToArray();

    private static FrameworkElement Build(UiText text, BandCards cards, params string[] expanded) =>
        CardBandRenderer.Build(cards, text, new HashSet<string>(expanded), _ => { });

    [Fact]
    public void CardsStackInOrder_HudIsAtTheBottom() => Sta(text =>
    {
        FrameworkElement band = Build(text, Cards(0, new HudModel(500, 0, 0, 0, false), Card("a", label: "first"), Card("b", label: "second")));

        Assert.Equal(new[] { "first", "second" }, All(band, "label").Cast<TextBlock>().Select(t => t.Text));
        var stack = (Panel)All(band, "stack").Single();
        Assert.Equal("hud", ((FrameworkElement)stack.Children[^1]).Uid);
    });

    [Fact]
    public void CardOutside_ShowsOnlyTheLabelAsText_BesideTheBadgeGlyph() => Sta(text =>
    {
        FrameworkElement band = Build(text, Cards(0, new HudModel(0, 0, 0, 0, false), Card("a", "badge_bored", "idle-job")));

        Assert.Equal(new[] { "idle-job" }, Texts(All(band, "card").Single()));
    });

    [Fact]
    public void ElevenBadges_AreDistinct() => Sta(text =>
    {
        var drawn = new HashSet<string>();
        foreach (string key in BadgeKeys)
        {
            FrameworkElement icon = BadgeIcons.Create(key);
            string shape = string.Join("|", Walk(icon).Select(e => e is TextBlock t ? t.Text : e is System.Windows.Shapes.Path p ? p.Data.ToString() : string.Empty));
            // Bored and off duty may share the clock; the translucent card tells them apart (F13).
            Assert.True(drawn.Add(shape) || key == "badge_off_duty", key + " looks like another badge");
        }
    });

    [Fact]
    public void OffDutyCard_IsTranslucent() => Sta(text =>
    {
        FrameworkElement band = Build(text, Cards(0, new HudModel(0, 0, 0, 0, false), Card("a"), Card("b", translucent: true)));

        Assert.Equal(new[] { 1.0, CardBandStyle.TranslucentOpacity }, All(band, "card").Select(c => c.Opacity));
    });

    [Fact]
    public void CallingCard_IsHighlighted() => Sta(text =>
    {
        FrameworkElement band = Build(text, Cards(0, new HudModel(0, 1, 0, 0, false), Card("a"), Card("b", "badge_asking", calling: true)));

        Assert.Single(All(band, "call_highlight"));
    });

    [Fact]
    public void UnpluggedCard_HasAGrayPortrait() => Sta(text =>
    {
        FrameworkElement band = Build(text, Cards(0, new HudModel(0, 0, 0, 0, false), Card("a", "badge_unplugged")));

        var portrait = (System.Windows.Shapes.Ellipse)All(band, "portrait").Single();
        // Gray means the gray ring color, or the gray-converted review image when the sample portraits are available (never a color fill).
        Assert.Same(PortraitImages.For("hatsune_miku", true) ?? CardBandStyle.Ring, portrait.Fill);
        Assert.NotSame(CardBandRenderer.PortraitFill("hatsune_miku"), portrait.Fill);
    });

    [Fact]
    public void Tree_ToggleOnlyWithRows_CollapsedUntilExpanded() => Sta(text =>
    {
        var row = new SubagentRow("x", 2, RowDot.Done, "Plan", false);
        BandCards cards = Cards(0, new HudModel(0, 0, 0, 0, false), Card("a"), Card("b", rows: row));

        FrameworkElement folded = Build(text, cards);
        Assert.Single(All(folded, "tree_toggle"));
        Assert.Empty(All(folded, "row_label"));

        FrameworkElement open = Build(text, cards, "b");
        Assert.Equal("Plan", ((TextBlock)All(open, "row_label").Single()).Text);
    });

    [Fact]
    public void Hud_ShowsWarningBeforeBalance_AndHidesEmptyParts() => Sta(text =>
    {
        FrameworkElement quiet = Build(text, Cards(0, new HudModel(500, 0, 0, 0, false)));
        Assert.Empty(All(quiet, "app_warning"));
        Assert.Empty(All(quiet, "tucked_chip"));
        Assert.Empty(All(quiet, "overflow_chip"));
        Assert.Single(All(quiet, "balance"));

        FrameworkElement busy = Build(text, Cards(3, new HudModel(500, 2, 1, 2, false)));
        var line = (Panel)All(busy, "hud_line").Single();
        Assert.Equal(new[] { "app_warning", "balance" }, line.Children.Cast<FrameworkElement>().Select(c => c.Uid).Take(2));
        Assert.Single(All(busy, "tucked_chip"));
        Assert.Single(All(busy, "overflow_chip"));
        Assert.Single(All(busy, "calls"));
    });
}
