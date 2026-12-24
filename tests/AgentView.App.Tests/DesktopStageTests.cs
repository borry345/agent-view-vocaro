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
        public Rig(GameData? data = null)
        {
            Stage = new DesktopStage(data ?? Fx.Defaults, new UiText(Fx.Defaults.Strings), Clock, Path.Combine(Fx.RepoRoot(), "assets"), Spy, Env, new Random(1),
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

    private static void Sta(Action<Rig> body) => Sta(null, body);

    private static void Sta(GameData? data, Action<Rig> body) => DesktopBodyTests.Sta(() =>
    {
        using var rig = new Rig(data);
        body(rig);
    });

    private const string Miku = "hatsune_miku";
    private const string Teto = "kasane_teto";

    /// <summary>The default reactions with a single idle behaviour, so that nobody walks off by itself.</summary>
    private static GameData Idling(string motion, params string[] without) => Fx.Defaults with
    {
        Behaviors = new BehaviorsConfig(1, Fx.Defaults.Behaviors.Behaviors.Where(b => !b.Idle && !without.Contains(b.Id))
            .Append(new DesktopBehavior("idle", new BehaviorStart(1), new BehaviorStep[] { new(motion, Sec: new[] { 9, 9 }) })).ToList()),
    };

    private static string Glyph(string emote) => Fx.Defaults.Emotes.Emotes[emote];

    /// <summary>Miku and Teto with one session each in the given state; null is without a session.</summary>
    private static BandModel Two(UnitState? miku, UnitState? teto)
    {
        var states = new[] { (Id: Miku, State: miku), (Id: Teto, State: teto) }.Where(s => s.State is not null).ToList();
        return Fx.Model(new[] { Fx.R(Miku, 1), Fx.R(Teto, 2) }, states.Select(s => Fx.S("s-" + s.Id, s.State!.Value)).ToList(),
            states.Select(s => Fx.A("s-" + s.Id, s.Id)).ToList());
    }

    /// <summary>Teto's work is just done.</summary>
    private static BandModel Finished(UnitState? miku) =>
        Two(miku, UnitState.Humming) with { Effects = new[] { new SessionEffect("s-" + Teto, new CardEffect("complete", 0, long.MaxValue, 0)) } };

    /// <summary>Two resting characters on the floor, Teto this far to the right of Miku.</summary>
    private static void Settle(Rig r, double apart)
    {
        r.Stage.Apply(Two(null, null));
        r.Run(0.1);
        Put(r, Miku, -29400, -28970);
        Put(r, Teto, -29400 + apart, -28970);
        r.Run(4);
    }

    private static void Put(Rig r, string key, double x, double y)
    {
        Point foot = r.Stage.FootOf(key);
        r.Stage.Press(key, foot);
        r.Stage.Move(key, new Point(x, y));
        r.Run(0.3);
        r.Stage.Lift(key, new Point(x, y));
    }

    /// <summary>The motions of a character one after another.</summary>
    private static List<string> Watch(Rig r, string key, double seconds)
    {
        var seen = new List<string>();
        for (int i = 0; i < seconds * 30; i++)
        {
            r.Run(0.03);
            if (seen.Count == 0 || seen[^1] != r.Stage.MotionOf(key))
            {
                seen.Add(r.Stage.MotionOf(key)!);
            }
        }

        return seen;
    }

    [Theory]
    [InlineData(150)]
    [InlineData(-150)]
    public void A_resting_character_cheers_for_a_worker_nearby_and_then_leaves_it_alone_for_a_while(double apart) => Sta(Idling("stand"), r =>
    {
        Settle(r, apart);
        Assert.Equal("stand", r.Stage.MotionOf(Miku));
        r.Stage.Apply(Two(null, UnitState.Working));
        Assert.Equal(new[] { "walk", "cheer" }, Watch(r, Miku, 1.2));
        Assert.Equal(apart < 0, r.Stage.FacesLeft(Miku));
        Assert.Equal(0.7 * 150, Gap(r, Miku, Teto), 0);

        List<string> seen = Watch(r, Miku, 100);
        Assert.Equal(new[] { "cheer", "stand" }, seen.Where(m => m is "cheer" or "stand").Take(2));
        Assert.Single(seen, "cheer");
        Assert.Contains("cheer", Watch(r, Miku, 90));
    });

    [Fact]
    public void Nobody_cheers_from_afar_from_a_seat_or_while_working()
    {
        Sta(Idling("stand", "highfive"), r =>
        {
            Settle(r, 230);
            r.Stage.Apply(Two(null, UnitState.Working));
            Assert.Equal(new[] { "stand" }, Watch(r, Miku, 20));
        });
        Sta(Idling("sit", "highfive"), r =>
        {
            Settle(r, 150);
            r.Stage.Apply(Two(null, UnitState.Working));
            Assert.Equal(new[] { "sit" }, Watch(r, Miku, 20));
        });
        Sta(Idling("stand", "highfive"), r =>
        {
            Settle(r, 150);
            r.Stage.Apply(Two(UnitState.Working, UnitState.Working));
            Assert.DoesNotContain("cheer", Watch(r, Miku, 20));
        });
    }

    [Fact]
    public void A_worker_on_another_surface_is_not_cheered_for() => Sta(Idling("stand", "highfive"), r =>
    {
        r.Env.Tops.Add(new WindowRect(5, -29500, -29300, -29100, -29200));
        Settle(r, 150);
        Put(r, Teto, -29350, -29400);
        r.Run(4);
        Assert.Equal(-29300, r.Stage.FootOf(Teto).Y);
        r.Stage.Apply(Two(null, UnitState.Working));
        Assert.Equal(new[] { "stand" }, Watch(r, Miku, 20));
    });

    private static double Gap(Rig r, string a, string b) => Math.Abs(r.Stage.FootOf(a).X - r.Stage.FootOf(b).X);

    [Fact]
    public void A_song_is_met_from_afar_and_accompanied_in_one_way_for_a_long_time() => Sta(Idling("stand", "highfive"), r =>
    {
        r.Stage.DevMode = () => true;
        Settle(r, -500);
        Pick(r, "sing_init");
        Assert.Equal(new[] { "stand" }, Watch(r, Teto, 5));

        Pick(r, "sing");
        Assert.Equal(new[] { "stand", "walk" }, Watch(r, Teto, 5));
        r.Run(5);
        Assert.False(r.Stage.FacesLeft(Teto));
        Assert.Equal(0.9 * 150, Gap(r, Teto, Miku), 0);
        string kept = Assert.Single(Watch(r, Teto, 20));
        Assert.Contains(kept, Ways);

        Pick(r, "sing_end");
        Assert.InRange(Watch(r, Teto, 3).Count, 2, 4);
        Assert.Equal(new[] { "stand" }, Watch(r, Teto, 10));
    });

    [Fact]
    public void A_seated_character_comes_to_the_song_and_a_very_distant_one_does_not()
    {
        Sta(Idling("sit", "highfive"), r =>
        {
            r.Stage.DevMode = () => true;
            Settle(r, 500);
            Assert.Equal("sit", r.Stage.MotionOf(Teto));
            Pick(r, "sing");
            Assert.Equal(new[] { "sit", "sit_to_stand", "walk" }, Watch(r, Teto, 2).SkipWhile(m => m != "sit"));
            r.Run(8);
            Assert.True(r.Stage.FacesLeft(Teto));
            Assert.Equal(0.9 * 150, Gap(r, Teto, Miku), 0);
        });
        Sta(Idling("stand", "highfive"), r =>
        {
            r.Stage.DevMode = () => true;
            Settle(r, 1210);
            Pick(r, "sing");
            Assert.Equal(new[] { "stand" }, Watch(r, Teto, 20));
        });
    }

    [Fact]
    public void One_on_the_way_to_a_song_gives_up_when_it_ends() => Sta(Idling("stand", "highfive"), r =>
    {
        r.Stage.DevMode = () => true;
        Settle(r, 700);
        Pick(r, "sing");
        r.Run(2);
        Assert.Equal("walk", r.Stage.MotionOf(Teto));
        Pick(r, "stand");
        r.Run(0.1);
        Assert.Equal(new[] { "stand" }, Watch(r, Teto, 5));
        Assert.InRange(Gap(r, Teto, Miku), 560, 600);
    });

    private static readonly string[] Ways = { "clap_stand", "clap_sit", "cheer", "hum_stand", "hum_sit", "sit" };

    [Fact]
    public void The_audience_changes_its_way_now_and_then_and_keeps_its_place() => Sta(Idling("stand", "highfive"), r =>
    {
        r.Stage.DevMode = () => true;
        Settle(r, -300);
        Pick(r, "sing");
        r.Run(10);
        double place = r.Stage.FootOf(Teto).X;
        List<string> seen = Watch(r, Teto, 200);

        // Each way for half a minute to a minute, and never the same one twice in a row.
        string[] ways = seen.Where(Ways.Contains).ToArray();
        Assert.InRange(ways.Length, 4, 8);
        Assert.True(ways.Distinct().Count() > 2, string.Join(" ", ways));
        Assert.All(ways.Zip(ways.Skip(1)), w => Assert.NotEqual(w.First, w.Second));
        Assert.DoesNotContain("walk", seen);
        Assert.DoesNotContain("stand", seen);
        Assert.Equal(place, r.Stage.FootOf(Teto).X);
    });

    private static readonly string[] Crowd = { Miku, Teto, "adachi_rei", "kagamine_rin", "kagamine_len", "megurine_luka" };

    /// <summary>All of the crowd stand at the given places, then Miku sings long enough for everyone to arrive.</summary>
    private static double[] Audience(Rig r, params double[] at)
    {
        r.Stage.DevMode = () => true;
        r.Stage.Apply(Model(Crowd));
        r.Run(0.1);
        for (int i = 0; i < Crowd.Length; i++)
        {
            Put(r, Crowd[i], at[i], -28970);
        }

        r.Run(4);
        Pick(r, "sing");
        r.Run(25);
        double singer = r.Stage.FootOf(Miku).X;
        Assert.Equal(at[0], singer, 0);
        double[] places = Crowd.Skip(1).Select(c => r.Stage.FootOf(c).X - singer).OrderBy(x => x).ToArray();
        Assert.All(Crowd.Skip(1), c => Assert.Equal(r.Stage.FootOf(c).X > singer, r.Stage.FacesLeft(c)));
        Assert.All(places, x => Assert.True(Math.Abs(x) >= (0.9 * 150) - 1, $"{x} from the singer"));
        Assert.All(places.Zip(places.Skip(1)), p => Assert.True(p.Second - p.First >= (0.6 * 150) - 1, $"{p.First} and {p.Second}"));
        return places;
    }

    [Fact]
    public void The_audience_stands_on_both_sides_without_overlapping() => Sta(Idling("stand", "highfive"), r =>
    {
        // Everybody starts on the same side, two of them on the same spot.
        double[] places = Audience(r, -29000, -28900, -28900, -28800, -28700, -28600);
        Assert.InRange(places.Count(x => x < 0), 2, 3);
        Assert.InRange(places.Max(x => Math.Abs(x)), 0, ((0.9 + (2 * 0.6)) * 150) + 1);
    });

    [Fact]
    public void At_the_edge_of_the_screen_everybody_is_on_the_open_side() => Sta(Idling("stand", "highfive"), r =>
    {
        double[] places = Audience(r, -29980, -29800, -29700, -29600, -29500, -29400);
        Assert.All(places, x => Assert.True(x > 0));
    });

    [Fact]
    public void On_a_window_the_places_end_with_it() => Sta(Idling("stand", "highfive"), r =>
    {
        r.Env.Tops.Add(new WindowRect(5, -29500, -29300, -29200, -29200));
        r.Stage.DevMode = () => true;
        r.Stage.Apply(Two(null, null));
        r.Run(0.5);
        Put(r, Miku, -29450, -29400);
        Put(r, Teto, -29480, -29400);
        r.Run(4);
        Assert.Equal((-29300, -29300), (r.Stage.FootOf(Miku).Y, r.Stage.FootOf(Teto).Y));
        Pick(r, "sing");
        r.Run(6);
        Assert.Equal(0.9 * 150, r.Stage.FootOf(Teto).X - r.Stage.FootOf(Miku).X, 0);
    });

    [Fact]
    public void Two_who_cheer_for_one_worker_take_different_places() => Sta(Idling("stand", "highfive"), r =>
    {
        const string Rei = "adachi_rei";
        var roster = new[] { Fx.R(Miku, 1), Fx.R(Teto, 2), Fx.R(Rei, 3) };
        r.Stage.Apply(Fx.Model(roster));
        r.Run(0.1);
        Put(r, Miku, -29200, -28970);
        Put(r, Teto, -29050, -28970);
        Put(r, Rei, -29050, -28970);
        r.Run(4);
        r.Stage.Apply(Fx.Model(roster, new[] { Fx.S("s1", UnitState.Working) }, new[] { Fx.A("s1", Miku) }));
        bool teto = false;
        bool rei = false;
        for (int i = 0; i < 300; i++)
        {
            r.Run(0.03);
            teto |= r.Stage.MotionOf(Teto) == "cheer";
            rei |= r.Stage.MotionOf(Rei) == "cheer";
        }

        Assert.Equal((true, true), (teto, rei));
        Assert.Equal(0.7 * 150, Gap(r, Teto, Miku), 0);
        Assert.Equal(0.7 * 150, Gap(r, Rei, Miku), 0);
        Assert.Equal(2 * 0.7 * 150, Gap(r, Teto, Rei), 0);
    });

    [Fact]
    public void A_place_where_someone_else_stands_is_not_taken() => Sta(Idling("stand", "highfive"), r =>
    {
        // Rei works on the place beside Miku that is closest to Teto.
        const string Rei = "adachi_rei";
        var roster = new[] { Fx.R(Miku, 1), Fx.R(Teto, 2), Fx.R(Rei, 3) };
        r.Stage.Apply(Fx.Model(roster));
        r.Run(0.1);
        Put(r, Miku, -29200, -28970);
        Put(r, Rei, -29095, -28970);
        Put(r, Teto, -29000, -28970);
        r.Run(4);
        r.Stage.Apply(Fx.Model(roster, new[] { Fx.S("s1", UnitState.Working), Fx.S("s2", UnitState.Working) },
            new[] { Fx.A("s1", Miku), Fx.A("s2", Rei) }));
        var cheeredAt = new HashSet<double>();
        for (int i = 0; i < 500; i++)
        {
            r.Run(0.03);
            if (r.Stage.MotionOf(Teto) == "cheer")
            {
                cheeredAt.Add(Math.Round(r.Stage.FootOf(Teto).X));
                Assert.True(Gap(r, Teto, Rei) >= 0.6 * 150 - 1, "on top of Rei");
                Assert.True(Gap(r, Teto, Miku) >= 0.6 * 150 - 1, "on top of Miku");
            }
        }

        // Once for each worker: beside Rei, then on Miku's far side.
        Assert.Equal(new[] { -29305.0, -28990.0 }, cheeredAt.OrderBy(x => x));
    });

    [Fact]
    public void Finished_work_is_applauded_at_any_distance_but_not_by_a_worker() => Sta(Idling("stand", "highfive", "cheer_worker"), r =>
    {
        Settle(r, 900);
        r.Stage.Apply(Two(null, UnitState.Working));
        r.Run(3);
        r.Stage.Apply(Finished(null));
        Assert.Equal(new[] { "clap_stand_init", "clap_stand", "stand" }, Watch(r, Miku, 5));

        r.Stage.Apply(Two(UnitState.Working, UnitState.Working));
        r.Run(3);
        r.Stage.Apply(Finished(UnitState.Working));
        Assert.Equal(new[] { "work_floor" }, Watch(r, Miku, 5));
    });

    [Theory]
    [InlineData("chat", 200, "talk")]
    [InlineData("praise", 200, "greet")]
    [InlineData("prank", 200, "laugh")]
    [InlineData("chat", 20, "talk")]
    [InlineData("chat", -20, "talk")]
    public void A_chatter_line_brings_two_neighbours_side_by_side_before_its_motion(string kind, double apart, string motion) => Sta(Idling("stand", "highfive"), r =>
    {
        Settle(r, apart);
        r.Stage.Apply(Two(null, null) with { Chat = new ChatLine(kind, "chat", "smile", Teto, Miku) });
        Assert.Equal(Glyph("chat"), r.Stage.BubbleTextOf(Teto));
        for (int i = 0; i < 100 && r.Stage.MotionOf(Teto) != motion; i++)
        {
            Assert.NotEqual(motion, r.Stage.MotionOf(Miku));
            r.Run(0.03);
        }

        Assert.Equal((motion, motion), (r.Stage.MotionOf(Miku), r.Stage.MotionOf(Teto)));
        Assert.Equal(0.65 * 150, Gap(r, Teto, Miku), 0);
        Assert.Equal((apart < 0, apart > 0), (r.Stage.FacesLeft(Miku), r.Stage.FacesLeft(Teto)));
        Assert.Equal(new[] { motion, "stand" }, Watch(r, Miku, 7));
    });

    [Fact]
    public void A_chatter_line_between_distant_ones_is_only_said() => Sta(Idling("stand", "highfive"), r =>
    {
        Settle(r, 300);
        r.Stage.Apply(Two(null, null) with { Chat = new ChatLine("chat", "chat", "smile", Teto, Miku) });
        Assert.NotNull(r.Stage.BubbleTextOf(Teto));
        Assert.Equal(new[] { "stand" }, Watch(r, Miku, 5));
    });

    [Fact]
    public void Partners_at_the_edge_of_the_screen_do_not_overlap() => Sta(Idling("stand", "highfive"), r =>
    {
        r.Stage.Apply(Two(null, null));
        r.Run(0.1);
        Put(r, Miku, -29980, -28970);
        Put(r, Teto, -29990, -28970);
        r.Run(4);
        r.Stage.Apply(Two(null, null) with { Chat = new ChatLine("chat", "chat", "smile", Teto, Miku) });
        r.Run(3);
        Assert.Equal(("talk", "talk"), (r.Stage.MotionOf(Miku), r.Stage.MotionOf(Teto)));
        Assert.Equal(0.65 * 150, r.Stage.FootOf(Teto).X - r.Stage.FootOf(Miku).X, 0);
    });

    [Fact]
    public void A_partner_that_is_called_away_is_not_waited_for() => Sta(Idling("sit"), r =>
    {
        Settle(r, 900);
        for (int i = 0; i < 6000 && r.Stage.MotionOf(Miku) != "walk" && r.Stage.MotionOf(Teto) != "walk"; i++)
        {
            r.Run(0.03);
        }

        // One walks over and the other one waits standing; now the walker gets work.
        bool mikuWalks = r.Stage.MotionOf(Miku) == "walk";
        r.Stage.Apply(Two(mikuWalks ? UnitState.Working : null, mikuWalks ? null : UnitState.Working));
        r.Run(1.5);
        Assert.Equal("sit", r.Stage.MotionOf(mikuWalks ? Teto : Miku));
    });

    [Fact]
    public void Petting_ends_a_reaction() => Sta(Idling("stand", "highfive"), r =>
    {
        Settle(r, 150);
        r.Stage.Apply(Two(null, UnitState.Working));
        r.Run(1.2);
        Assert.Equal("cheer", r.Stage.MotionOf(Miku));
        r.Stage.MenuFor(Miku)!.Items.OfType<MenuItem>().Single(m => (string)m.Tag == "pet").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { "pet", "stand" }, Watch(r, Miku, 5));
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
        BandModel model = Model("hatsune_miku", "kasane_teto") with { Chat = new ChatLine("chat", "chat", "smile", "hatsune_miku", "kasane_teto") };
        r.Stage.Apply(model);
        r.Run(0.5);

        Assert.Equal(Glyph("chat"), r.Stage.BubbleTextOf("hatsune_miku"));
        r.Run(7);
        r.Stage.Apply(model);
        r.Run(0.1);
        Assert.Null(r.Stage.BubbleTextOf("hatsune_miku"));
    });

    /// <summary>The bubbles of a character over some seconds, each once; "-" is none.</summary>
    private static List<string> Bubbles(Rig r, string key, double seconds)
    {
        var seen = new List<string>();
        for (int i = 0; i < seconds * 30; i++)
        {
            string now = r.Stage.BubbleTextOf(key) ?? "-";
            if (seen.Count == 0 || seen[^1] != now)
            {
                seen.Add(now);
            }

            r.Run(0.03);
        }

        return seen;
    }

    [Theory]
    [InlineData(200, null)]
    [InlineData(900, null)]
    [InlineData(200, UnitState.Working)]
    public void F10_the_partner_answers_when_the_bubble_of_the_speaker_is_over(double apart, UnitState? state) => Sta(Idling("stand", "highfive"), r =>
    {
        Settle(r, apart);
        r.Stage.Apply(Two(state, state) with { Chat = new ChatLine("chat", "coffee", "thumbsup", Teto, Miku) });
        long start = r.Clock.Now;
        while (r.Stage.BubbleTextOf(Teto) is not null)
        {
            Assert.Equal((Glyph("coffee"), null), (r.Stage.BubbleTextOf(Teto), r.Stage.BubbleTextOf(Miku)));
            r.Run(0.03);
        }

        Assert.InRange(r.Clock.Now - start, 6000, 6040);
        Assert.Equal(new[] { Glyph("thumbsup"), "-" }, Bubbles(r, Miku, 8));
        Assert.InRange(r.Clock.Now - start, 12000, 15000);
        Assert.Null(r.Stage.BubbleTextOf(Teto));
    });

    [Fact]
    public void F10_a_solo_line_and_a_partner_that_is_not_there_get_no_answer() => Sta(r =>
    {
        r.Stage.Apply(Model(Miku) with { Chat = new ChatLine("solo", "note", null, Miku, null) });
        Assert.Equal(new[] { Glyph("note"), "-" }, Bubbles(r, Miku, 14));
        r.Stage.Apply(Model(Miku) with { Chat = new ChatLine("chat", "chat", "smile", Miku, Teto) });
        Assert.Equal(new[] { Glyph("chat"), "-" }, Bubbles(r, Miku, 14));
    });

    [Fact]
    public void F9_the_icons_of_a_reaction_follow_each_other() => Sta(r =>
    {
        r.Stage.Apply(Model(Miku));
        r.Stage.Emote(Miku, new[] { "gift", "smile" });
        var text = (TextBlock)r.Stage.WindowOf(Miku)!.Bubble.Child;
        Assert.Equal((20.0, "Segoe UI Emoji"), (text.FontSize, text.FontFamily.Source));
        r.Run(5.9);
        Assert.Equal(Glyph("gift"), r.Stage.BubbleTextOf(Miku));
        r.Run(0.2);
        Assert.Equal(Glyph("smile"), r.Stage.BubbleTextOf(Miku));
        r.Run(5.7);
        Assert.Equal(new[] { Glyph("smile"), "-" }, Bubbles(r, Miku, 8));

        r.Stage.Emote(Miku, Array.Empty<string>());
        Assert.Null(r.Stage.BubbleTextOf(Miku));
    });

    [Fact]
    public void F9_a_new_bubble_replaces_the_one_shown_and_the_ones_to_come() => Sta(r =>
    {
        r.Stage.Apply(Model(Miku, Teto) with { Chat = new ChatLine("chat", "chat", "smile", Miku, Teto) });
        r.Stage.Emote(Miku, new[] { "gift", "smile" });
        r.Stage.Emote(Teto, new[] { "blush" });
        r.Stage.Emote(Miku, new[] { "yum" });
        Assert.Equal(Glyph("blush"), r.Stage.BubbleTextOf(Teto));
        Assert.Equal(new[] { Glyph("yum"), "-" }, Bubbles(r, Miku, 14));
        Assert.Null(r.Stage.BubbleTextOf(Teto));
    });

    [Fact]
    public void F10_an_answer_replaces_the_rest_of_an_older_reaction() => Sta(r =>
    {
        r.Stage.Apply(Model(Miku, Teto));
        r.Stage.Emote(Teto, new[] { "gift", "yum", "love" });
        r.Run(1);
        r.Stage.Apply(Model(Miku, Teto) with { Chat = new ChatLine("chat", "chat", "smile", Miku, Teto) });
        Assert.Equal(new[] { Glyph("gift"), Glyph("yum"), Glyph("smile"), "-" }, Bubbles(r, Teto, 20));
    });

    [Fact]
    public void F9_a_failed_command_is_told_in_words() => Sta(r =>
    {
        r.Stage.Apply(Model(Miku));
        r.Stage.Emote(Miku, new[] { "smile" });
        r.Stage.Say(Miku, "재화가 부족해요");
        var text = (TextBlock)r.Stage.WindowOf(Miku)!.Bubble.Child;
        Assert.Equal("재화가 부족해요", r.Stage.BubbleTextOf(Miku));
        Assert.Equal((13.0, SystemFonts.MessageFontFamily), (text.FontSize, text.FontFamily));
        Assert.Equal(new[] { "재화가 부족해요", "-" }, Bubbles(r, Miku, 14));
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
        Assert.Equal(Fx.Defaults.Behaviors.Behaviors.Single(b => b.Id == "highfive").Steps[0].Approach!.Value * Fx.Defaults.Desktop.DisplayHeight,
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
