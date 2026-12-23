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

        public List<WindowRect> Tops { get; } = new();

        public IReadOnlyList<WindowRect> Windows() => Tops;

        public bool Fullscreen() => IsFullscreen;
    }

    private sealed class Spy : IDesktopActions
    {
        public List<string> Calls { get; } = new();

        public void Talk(string charId) => Calls.Add("talk:" + charId);

        public void Pet(string charId) => Calls.Add("pet:" + charId);

        public bool SnackAccepted { get; set; } = true;

        public bool Snack(string charId)
        {
            Calls.Add("snack:" + charId);
            return SnackAccepted;
        }

        public void Assign(string sid, string charId) => Calls.Add("assign:" + sid + ":" + charId);

        public void Reply(string sid, string? aid, Point screenPx) => Calls.Add("reply:" + sid);

        public void OpenTerminal(int pid) => Calls.Add("terminal:" + pid);
    }

    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            Stage = new DesktopStage(Fx.Defaults, new UiText(Fx.Defaults.Strings), Clock, Path.Combine(Fx.RepoRoot(), "assets"), Spy, Env, new Random(1),
                new Sounds(Path.Combine(Fx.RepoRoot(), "assets"), () => false));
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
        Fx.Model(new[] { Fx.R("hatsune_miku", 1) }, new[] { Fx.S("s1", UnitState.Asking) }, new[] { Fx.A("s1", "hatsune_miku") });

    private static void Sta(Action<Rig> body) => DesktopBodyTests.Sta(() =>
    {
        using var rig = new Rig();
        body(rig);
    });

    [Fact]
    public void One_window_per_roster_character_and_none_after_off() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku", "kasane_teto"));
        r.Run(0.5);

        Assert.Equal(new[] { "hatsune_miku", "kasane_teto" }, r.Stage.ActorKeys.OrderBy(k => k));
        Assert.All(r.Stage.ActorKeys, k => Assert.True(r.Stage.WindowOf(k)!.IsVisible));

        r.Stage.Apply(Model("hatsune_miku"));
        Assert.Equal(new[] { "hatsune_miku" }, r.Stage.ActorKeys);

        r.Stage.SetActive(false);
        Assert.Empty(r.Stage.ActorKeys);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_snack_is_eaten_only_when_it_is_accepted(bool accepted) => Sta(r =>
    {
        r.Spy.SnackAccepted = accepted;
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "snack")
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        r.Run(0.2);

        Assert.Equal(new[] { "snack:hatsune_miku" }, r.Spy.Calls);
        Assert.Equal(accepted, r.Stage.MotionOf("hatsune_miku") == "eat");
    });

    [Fact]
    public void Developer_mode_lets_every_motion_be_picked_from_the_menu() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Assert.DoesNotContain(r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>(), i => (string)i.Tag == "motion");

        r.Stage.DevMode = () => true;
        MenuItem motions = r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "motion");
        List<MenuItem> entries = motions.Items.OfType<MenuItem>().ToList();
        Assert.Equal(68, entries.Count);
        entries.Single(i => (string)i.Tag == "play_piano").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        r.Run(3);
        Assert.Equal("play_piano", r.Stage.MotionOf("hatsune_miku"));

        r.Stage.DevMode = () => false;
        r.Run(0.5);
        Assert.NotEqual("play_piano", r.Stage.MotionOf("hatsune_miku"));
    });

    [Fact]
    public void A_session_character_can_be_swapped_from_its_menu() => Sta(r =>
    {
        r.Stage.Apply(Fx.Model(new[] { Fx.R("hatsune_miku", 1), Fx.R("kasane_teto", 2) }, new[] { Fx.S("s1", UnitState.Asking) }, new[] { Fx.A("s1", "hatsune_miku") }));
        r.Run(0.5);
        Assert.DoesNotContain(r.Stage.MenuFor("kasane_teto")!.Items.OfType<MenuItem>(), i => (string)i.Tag == "swap");

        MenuItem swap = r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "swap");
        swap.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "kasane_teto").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { "assign:s1:kasane_teto" }, r.Spy.Calls);
    });

    [Fact]
    public void A_fullscreen_app_hides_every_window() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        r.Env.IsFullscreen = true;
        r.Run(0.5);
        Assert.False(r.Stage.WindowOf("hatsune_miku")!.IsVisible);

        r.Env.IsFullscreen = false;
        r.Run(0.5);
        Assert.True(r.Stage.WindowOf("hatsune_miku")!.IsVisible);
    });

    [Fact]
    public void A_click_talks_and_a_click_on_a_caller_opens_the_reply() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Click(r, "hatsune_miku", 0);

        r.Stage.Apply(Calling());
        r.Run(0.5);
        Click(r, "hatsune_miku", 4);

        Assert.Equal(new[] { "talk:hatsune_miku", "reply:s1" }, r.Spy.Calls);
    });

    [Fact]
    public void Moving_past_the_threshold_drags_instead_of_clicking() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Point foot = r.Stage.FootOf("hatsune_miku");

        r.Stage.Press("hatsune_miku", foot);
        r.Stage.Move("hatsune_miku", new Point(foot.X + 40, foot.Y - 200));
        r.Run(0.2);
        Assert.Equal(new Point(foot.X + 40, foot.Y - 200), r.Stage.FootOf("hatsune_miku"));
        r.Stage.Lift("hatsune_miku", new Point(foot.X + 40, foot.Y - 200));
        r.Run(2);

        Assert.Equal(foot.Y, r.Stage.FootOf("hatsune_miku").Y);
        Assert.Empty(r.Spy.Calls);
    });

    [Fact]
    public void Letting_go_while_moving_throws_the_character() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Point foot = r.Stage.FootOf("hatsune_miku");

        Flick(r);
        r.Run(0.1);
        Assert.Equal("fall", r.Stage.MotionOf("hatsune_miku"));
        r.Run(1.5);
        Assert.Equal("splat", r.Stage.MotionOf("hatsune_miku"));
        r.Run(3);

        Assert.Equal(foot.Y, r.Stage.FootOf("hatsune_miku").Y);
        Assert.True(r.Stage.FootOf("hatsune_miku").X > -29200);
    });

    [Fact]
    public void A_dropped_character_lands_flat_too() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        r.Stage.Press("hatsune_miku", r.Stage.FootOf("hatsune_miku"));
        r.Stage.Move("hatsune_miku", new Point(-29500, -29100));
        r.Run(0.3);
        r.Stage.Lift("hatsune_miku", new Point(-29500, -29100));
        r.Run(0.8);
        Assert.Equal("splat", r.Stage.MotionOf("hatsune_miku"));
    });

    [Fact]
    public void A_click_on_a_sulking_character_sulks_and_a_call_still_opens_the_reply() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        for (int i = 0; i < 4; i++)
        {
            Flick(r);
            r.Run(0.2);
        }

        r.Run(2.8);
        Assert.Equal("splat_to_sob", r.Stage.MotionOf("hatsune_miku"));
        r.Run(8);
        Click(r, "hatsune_miku", 0);
        r.Run(0.1);
        Assert.Equal("sulk", r.Stage.MotionOf("hatsune_miku"));
        Assert.Empty(r.Spy.Calls);

        r.Stage.Apply(Calling());
        r.Run(0.5);
        Click(r, "hatsune_miku", 0);
        Assert.Equal(new[] { "reply:s1" }, r.Spy.Calls);

        // Petting makes up for it.
        r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>().Single(m => (string)m.Tag == "pet")
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.1);
        Click(r, "hatsune_miku", 0);
        Assert.Equal("talk:hatsune_miku", r.Spy.Calls[^1]);
    });

    /// <summary>Drags to the middle of the area, then lets go while moving to the right.</summary>
    private static void Flick(Rig r)
    {
        r.Stage.Press("hatsune_miku", r.Stage.FootOf("hatsune_miku"));
        r.Stage.Move("hatsune_miku", new Point(-29500, -29400));
        r.Run(0.3);
        for (int i = 1; i <= 4; i++)
        {
            r.Clock.Now += 20;
            r.Stage.Move("hatsune_miku", new Point(-29500 + (i * 20), -29400));
        }

        r.Stage.Lift("hatsune_miku", new Point(-29420, -29400));
    }

    [Fact]
    public void The_menu_has_the_desktop_items_and_runs_them() => Sta(r =>
    {
        r.Stage.Apply(Calling());
        r.Run(0.5);
        ContextMenu menu = r.Stage.MenuFor("hatsune_miku")!;
        var items = menu.Items.OfType<MenuItem>().ToDictionary(i => (string)i.Tag);

        Assert.Equal(new[] { "header", "reply", "terminal", "talk", "snack", "pet", "bonk" }, items.Keys);
        Assert.False(items["terminal"].IsEnabled);
        items["pet"].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        items["bonk"].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { "pet:hatsune_miku" }, r.Spy.Calls);
        r.Run(0.1);
        Assert.Equal("bonk", r.Stage.MotionOf("hatsune_miku"));
    });

    [Fact]
    public void A_chatter_line_is_said_once_and_the_pair_faces_each_other() => Sta(r =>
    {
        BandModel model = Model("hatsune_miku", "kasane_teto") with { Chat = new ChatLine("chat", "note", "chatter.chat.1", "hatsune_miku", "kasane_teto") };
        r.Stage.Apply(model);
        r.Run(0.5);

        Assert.Equal("오늘 뭐 했어?", r.Stage.BubbleTextOf("hatsune_miku"));
        r.Run(7);
        r.Stage.Apply(model);
        r.Run(0.1);
        Assert.Null(r.Stage.BubbleTextOf("hatsune_miku"));
    });

    [Fact]
    public void A_caller_shows_the_mark_picture_and_pet_and_bonk_show_their_effects() => Sta(r =>
    {
        r.Stage.Apply(Calling());
        r.Run(0.5);
        Assert.True(r.Stage.WindowOf("hatsune_miku")!.MarkShown);

        ContextMenu menu = r.Stage.MenuFor("hatsune_miku")!;
        menu.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "bonk").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        r.Run(0.2);
        Assert.True(r.Stage.WindowOf("hatsune_miku")!.EffectShown);
        r.Run(2);
        Assert.False(r.Stage.WindowOf("hatsune_miku")!.EffectShown);
    });

    [Fact]
    public void A_dropped_character_lands_on_a_window_top() => Sta(r =>
    {
        r.Env.Tops.Add(new WindowRect(5, -29900, -29500, -29300, -29100));
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Point foot = r.Stage.FootOf("hatsune_miku");

        r.Stage.Press("hatsune_miku", foot);
        r.Stage.Move("hatsune_miku", new Point(-29600, -29700));
        r.Stage.Lift("hatsune_miku", new Point(-29600, -29700));
        r.Run(1.5);
        Assert.Equal(-29500, r.Stage.FootOf("hatsune_miku").Y);

        r.Env.Tops.Clear();
        r.Run(2.5);
        Assert.Equal(foot.Y, r.Stage.FootOf("hatsune_miku").Y);
    });

    [Fact]
    public void A_window_top_with_no_room_for_the_mark_is_not_stood_on() => Sta(r =>
    {
        // 170 px under the work area top: the body would fit, the "?" over its head would not.
        r.Env.Tops.Add(new WindowRect(5, -29900, -29830, -29300, -29100));
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Point foot = r.Stage.FootOf("hatsune_miku");

        r.Stage.Press("hatsune_miku", foot);
        r.Stage.Move("hatsune_miku", new Point(-29600, -29900));
        r.Stage.Lift("hatsune_miku", new Point(-29600, -29900));
        r.Run(2.5);

        Assert.Equal(foot.Y, r.Stage.FootOf("hatsune_miku").Y);
    });

    [Fact]
    public void A_reply_opened_from_a_character_stays_on_that_monitor()
    {
        var left = new System.Drawing.Rectangle(0, 0, 1920, 1040);
        var right = new System.Drawing.Rectangle(1920, 0, 2560, 1400);
        var areas = new[] { left, right };

        Assert.Equal(left, AgentView.App.Cards.CardBandWindow.ReplyArea(new Point(300, 900), areas, right));
        Assert.Equal(right, AgentView.App.Cards.CardBandWindow.ReplyArea(null, areas, right));
        Assert.Equal(right, AgentView.App.Cards.CardBandWindow.ReplyArea(new Point(-50, -50), areas, right));
    }

    [Fact]
    public void Two_resting_characters_meet_and_highfive() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku", "kasane_teto"));
        bool met = false;
        for (int i = 0; i < 600 && !met; i++)
        {
            r.Run(0.5);
            met = r.Stage.MotionOf("hatsune_miku") == "highfive" && r.Stage.MotionOf("kasane_teto") == "highfive";
        }

        Assert.True(met);
        Assert.Equal(Fx.Defaults.Desktop.Highfive.Gap * Fx.Defaults.Desktop.DisplayHeight,
            Math.Abs(r.Stage.FootOf("hatsune_miku").X - r.Stage.FootOf("kasane_teto").X), 0);
    });

    [Fact]
    public void Reply_card_is_found_among_all_members()
    {
        SessionCard card = new(CardKind.Session, "s1", "hatsune_miku", false, UnitState.Asking, 0, "b", "l", null, null, true, false, null,
            Array.Empty<SubagentRow>(), new PortraitRef("hatsune_miku", "default", false));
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

    [Fact]
    public void Anger_after_bonks_puts_bolts_around_the_head() => Sta(r =>
    {
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        int most = 0;
        for (int i = 0; i < 20 && most == 0; i++)
        {
            r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>().Single(m => (string)m.Tag == "bonk")
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            for (int step = 0; step < 55; step++)
            {
                r.Run(0.1);
                most = Math.Max(most, r.Stage.WindowOf("hatsune_miku")!.BoltsShown);
            }
        }

        Assert.InRange(most, 1, 5);
    });

    [Theory]
    [InlineData("cheer", true, 0)]
    [InlineData("cheer_jump", true, 0)]
    [InlineData("clap_stand", true, 0)]
    [InlineData("clap_sit", true, 0)]
    [InlineData("clap_stand_init", false, 0)]
    [InlineData("clap_sit_init", false, 0)]
    [InlineData("hum_sit", false, 1)]
    [InlineData("hum_stand", false, 1)]
    [InlineData("sing", false, 4)]
    [InlineData("stand", false, 0)]
    public void The_motion_picks_the_glowstick_or_the_notes(string motion, bool glowstick, int notes) => Sta(r =>
    {
        r.Stage.DevMode = () => true;
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        Pick(r, motion);
        r.Run(1);

        ActorWindow window = r.Stage.WindowOf("hatsune_miku")!;
        Assert.Equal(motion, r.Stage.MotionOf("hatsune_miku"));
        Assert.Equal((glowstick, notes), (window.GlowstickShown, window.NotesShown));

        Pick(r, "stand");
        r.Run(0.1);
        Assert.Equal((false, 0), (window.GlowstickShown, window.NotesShown));
    });

    [Fact]
    public void Notes_start_over_when_the_motion_does() => Sta(r =>
    {
        r.Stage.DevMode = () => true;
        r.Stage.Apply(Model("hatsune_miku"));
        r.Run(0.5);
        ActorWindow window = r.Stage.WindowOf("hatsune_miku")!;
        foreach (string motion in new[] { "sing", "sing" })
        {
            Pick(r, motion);
            r.Run(0.05);
            Assert.Equal(1, window.NotesShown);
            r.Run(1);
            Assert.Equal(4, window.NotesShown);
        }
    });

    [Theory]
    [InlineData("hatsune_miku", "sing")]
    [InlineData("hatsune_miku", "clap_sit")]
    [InlineData("nobody", "sing")]
    public void Glowstick_and_notes_stay_inside_the_window_at_every_size(string charId, string motion) => DesktopBodyTests.Sta(() =>
    {
        string assets = Path.Combine(Fx.RepoRoot(), "assets");
        ActorEffects fx = ActorEffects.Load(assets);
        foreach (int percent in Fx.Defaults.Desktop.SizeOptions)
        {
            DesktopConfig cfg = Fx.Defaults.Desktop.Sized(percent);
            ActorBody body = ActorBody.Load(assets, charId, "default", false, cfg);
            body.Play(motion);
            var window = new ActorWindow(body);
            double size = cfg.MarkSize * 0.6;
            window.ShowGlowstick(fx.Glowstick[0], cfg.EffectSize);
            for (double t = 0; t < 30; t += 0.033)
            {
                window.ShowNotes(fx.Notes, EffectTimeline.PopNotes(t, 7, 6, window.HeadRadius, size), size);
                AssertInside(window);
                window.ShowNotes(fx.Notes, EffectTimeline.FloatNotes(t, 7, 6, window.HeadRadius, size), size);
                AssertInside(window);
            }

            window.Shut();
        }
    });

    private static void AssertInside(ActorWindow window)
    {
        foreach (Image image in ((Canvas)window.Content).Children.OfType<Image>().Where(i => i.Visibility == Visibility.Visible))
        {
            double scale = image.RenderTransform is System.Windows.Media.ScaleTransform s ? s.ScaleX : 1;
            double grown = image.Width * (scale - 1) / 2;
            double left = Canvas.GetLeft(image) - grown;
            double top = Canvas.GetTop(image) - grown;
            Assert.True(left >= 0 && top >= 0 && left + (image.Width * scale) <= window.Width && top + (image.Height * scale) <= window.Height,
                $"{left:0.0},{top:0.0} size {image.Width * scale:0.0} in {window.Width:0.0}x{window.Height:0.0}");
        }
    }

    private static void Pick(Rig r, string motion) =>
        r.Stage.MenuFor("hatsune_miku")!.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "motion")
            .Items.OfType<MenuItem>().Single(i => (string)i.Tag == motion).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [Fact]
    public void A_permission_call_has_the_lettered_bubble_not_a_picture() => Sta(r =>
    {
        r.Stage.Apply(Fx.Model(new[] { Fx.R("hatsune_miku", 1) }, new[] { Fx.S("s1", UnitState.Permission) }, new[] { Fx.A("s1", "hatsune_miku") }));
        r.Run(1);

        Assert.False(r.Stage.WindowOf("hatsune_miku")!.MarkShown);
        Assert.Equal("!", r.Stage.BubbleTextOf("hatsune_miku"));
    });
}
