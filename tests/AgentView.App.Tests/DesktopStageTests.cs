using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MenuItem = System.Windows.Controls.MenuItem;
using AgentView.App.Desktop;
using AgentView.Core.Desktop;
using AgentView.Core.Time;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA23-8: windows, clicks, drags and hiding. The fake work area is far off screen so nothing flashes.</summary>
public sealed class DesktopStageTests
{
    private sealed class Clock : IClockSource
    {
        public long Now { get; set; } = 1000;

        public long WallMs() => Now;

        public long MonoMs() => Now;
    }

    private sealed class Env : IDesktopEnvironment
    {
        public bool IsFullscreen { get; set; }

        public DesktopBounds Bounds() => new(-30000, -30000, -28080, -28960);

        public double Dpr() => 1;

        public IReadOnlyList<WindowRect> Windows() => Array.Empty<WindowRect>();

        public bool Fullscreen() => IsFullscreen;
    }

    private sealed class Spy : IDesktopActions
    {
        public List<string> Calls { get; } = new();

        public void Talk(string charId) => Calls.Add("talk:" + charId);

        public void Pet(string charId) => Calls.Add("pet:" + charId);

        public void Reply(string sid, string? aid, Point screenPx) => Calls.Add("reply:" + sid);

        public void OpenTerminal(int pid) => Calls.Add("terminal:" + pid);
    }

    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            Stage = new DesktopStage(Fx.Defaults, new UiText(Fx.Defaults.Strings), Clock, Path.Combine(Fx.RepoRoot(), "assets"), Spy, Env, new Random(1));
            Stage.SetActive(true);
        }

        public Clock Clock { get; } = new();

        public Env Env { get; } = new();

        public Spy Spy { get; } = new();

        public DesktopStage Stage { get; }

        public void Run(double seconds)
        {
            for (int i = 0; i < seconds * 30; i++)
            {
                Clock.Now += 33;
                Stage.Advance();
            }
        }

        public void Dispose() => Stage.Dispose();
    }

    private static BandModel Model(params string[] chars) =>
        Fx.Model(chars.Select((c, i) => Fx.R(c, i + 1)).ToList());

    private static BandModel Calling() =>
        Fx.Model(new[] { Fx.R("miku", 1) }, new[] { Fx.S("s1", UnitState.Asking) }, new[] { Fx.A("s1", "miku") });

    private static void Sta(Action<Rig> body) => DesktopBodyTests.Sta(() =>
    {
        using var rig = new Rig();
        body(rig);
    });

    [Fact]
    public void One_window_per_roster_character_and_none_after_off() => Sta(r =>
    {
        r.Stage.Apply(Model("miku", "teto"));
        r.Run(0.5);

        Assert.Equal(new[] { "miku", "teto" }, r.Stage.ActorKeys.OrderBy(k => k));
        Assert.All(r.Stage.ActorKeys, k => Assert.True(r.Stage.WindowOf(k)!.IsVisible));

        r.Stage.Apply(Model("miku"));
        Assert.Equal(new[] { "miku" }, r.Stage.ActorKeys);

        r.Stage.SetActive(false);
        Assert.Empty(r.Stage.ActorKeys);
    });

    [Fact]
    public void A_fullscreen_app_hides_every_window() => Sta(r =>
    {
        r.Stage.Apply(Model("miku"));
        r.Run(0.5);
        r.Env.IsFullscreen = true;
        r.Run(0.5);
        Assert.False(r.Stage.WindowOf("miku")!.IsVisible);

        r.Env.IsFullscreen = false;
        r.Run(0.5);
        Assert.True(r.Stage.WindowOf("miku")!.IsVisible);
    });

    [Fact]
    public void A_click_talks_and_a_click_on_a_caller_opens_the_reply() => Sta(r =>
    {
        r.Stage.Apply(Model("miku"));
        r.Run(0.5);
        Click(r, "miku", 0);

        r.Stage.Apply(Calling());
        r.Run(0.5);
        Click(r, "miku", 4);

        Assert.Equal(new[] { "talk:miku", "reply:s1" }, r.Spy.Calls);
    });

    [Fact]
    public void Moving_past_the_threshold_drags_instead_of_clicking() => Sta(r =>
    {
        r.Stage.Apply(Model("miku"));
        r.Run(0.5);
        Point foot = r.Stage.FootOf("miku");

        r.Stage.Press("miku", foot);
        r.Stage.Move("miku", new Point(foot.X + 40, foot.Y - 200));
        r.Run(0.2);
        Assert.Equal(new Point(foot.X + 40, foot.Y - 200), r.Stage.FootOf("miku"));
        r.Stage.Lift("miku", new Point(foot.X + 40, foot.Y - 200));
        r.Run(2);

        Assert.Equal(foot.Y, r.Stage.FootOf("miku").Y);
        Assert.Empty(r.Spy.Calls);
    });

    [Fact]
    public void The_menu_has_the_desktop_items_and_runs_them() => Sta(r =>
    {
        r.Stage.Apply(Calling());
        r.Run(0.5);
        ContextMenu menu = r.Stage.MenuFor("miku")!;
        var items = menu.Items.OfType<MenuItem>().ToDictionary(i => (string)i.Tag);

        Assert.Equal(new[] { "header", "reply", "terminal", "talk", "pet", "bonk" }, items.Keys);
        Assert.False(items["terminal"].IsEnabled);
        items["pet"].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        items["bonk"].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { "pet:miku" }, r.Spy.Calls);
        r.Run(0.1);
        Assert.Equal("bonk", r.Stage.MotionOf("miku"));
    });

    [Fact]
    public void A_chatter_line_is_said_once_and_the_pair_faces_each_other() => Sta(r =>
    {
        BandModel model = Model("miku", "teto") with { Chat = new ChatLine("chat", "note", "chatter.chat.1", "miku", "teto") };
        r.Stage.Apply(model);
        r.Run(0.5);

        Assert.Equal("오늘 뭐 했어?", r.Stage.BubbleTextOf("miku"));
        r.Run(7);
        r.Stage.Apply(model);
        r.Run(0.1);
        Assert.Null(r.Stage.BubbleTextOf("miku"));
    });

    [Fact]
    public void Reply_card_is_found_among_all_members()
    {
        SessionCard card = new(CardKind.Session, "s1", "miku", false, UnitState.Asking, 0, "b", "l", null, null, true, false, null,
            Array.Empty<SubagentRow>(), new PortraitRef("miku", "default", false));
        var cards = new BandCards(Array.Empty<SessionCard>(), 1, new HudModel(0, 1, 0, 1, false), null, new[] { card });

        Assert.Same(card, AgentView.App.Cards.CardBandWindow.ReplyCard(cards, "s1"));
        Assert.Null(AgentView.App.Cards.CardBandWindow.ReplyCard(cards, "s2"));
    }

    private static void Click(Rig r, string key, double jitter)
    {
        Point foot = r.Stage.FootOf(key);
        r.Stage.Press(key, foot);
        r.Stage.Move(key, new Point(foot.X + jitter, foot.Y));
        r.Stage.Lift(key, new Point(foot.X + jitter, foot.Y));
    }
}
