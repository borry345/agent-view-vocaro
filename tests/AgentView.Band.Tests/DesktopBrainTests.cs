using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Desktop;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>TA23-4: which motion a character plays and where it walks.</summary>
public sealed class DesktopBrainTests
{
    private static readonly GameData Data = AgentView.Data.GameDataLoader.Load(string.Empty).Data;
    private static readonly DesktopConfig Cfg = Data.Desktop;
    private static readonly DesktopBounds Bounds = new(0, 0, 1920, 1040);
    private static readonly Surface[] Floor = { new(0, 1920, 1040, 0) };
    private static readonly PhysicsConfig Physics = new(1600, 1200, 60);

    private long _now;
    private BodyState _body = At(100);

    private static BodyState At(double x) => new(x, 1040, BodyMode.Standing, 0, 0, false, null, false);

    private static ActorInput In(Situation s, string? sid = "s1") => new("hatsune_miku", "hatsune_miku", s, sid, null, null);

    private static ActorBrain Brain(int seed = 1) => new(Cfg, Data.Behaviors, new Random(seed));

    /// <summary>Data behaviour by id.</summary>
    private static DesktopBehavior B(string id) => Data.Behaviors.Behaviors.Single(b => b.Id == id);

    private static DesktopBehavior Idle(string motion, int sec = 60) =>
        new(motion, new BehaviorStart(1), new BehaviorStep[] { new(motion, Sec: new[] { sec, sec }) });

    private static BehaviorsConfig Only(params DesktopBehavior[] behaviors) => new(1, behaviors);

    private List<BrainStep> Run(ActorBrain brain, ActorInput input, double seconds)
    {
        var steps = new List<BrainStep>();
        for (int i = 0; i < seconds * 30; i++)
        {
            _now += 33;
            BrainStep step = brain.Tick(input, _body, _now, Bounds, 0);
            _body = BodyPhysics.Step(step.Body, Floor, Bounds, Physics, 1.0 / 30);
            steps.Add(step);
        }

        return steps;
    }

    private static string[] Distinct(IEnumerable<BrainStep> steps)
    {
        var motions = new List<string>();
        foreach (BrainStep s in steps)
        {
            if (motions.Count == 0 || motions[^1] != s.Motion)
            {
                motions.Add(s.Motion);
            }
        }

        return motions.ToArray();
    }

    [Fact]
    public void A_call_waves_in_place_then_walks_to_the_bottom_center()
    {
        ActorBrain brain = Brain();
        List<BrainStep> steps = Run(brain, In(Situation.Asking), 30);

        Assert.Equal(new[] { "wave", "walk", "question" }, Distinct(steps));
        Assert.Equal(100, steps.First(s => s.Motion == "walk").Body.X, 0);
        Assert.Equal(960, _body.X);
        Assert.All(steps, s => Assert.Equal(CallBubble.Question, s.Bubble));

        // The next call walks to the middle again.
        Run(brain, In(Situation.Working), 1);
        _body = At(100);
        Assert.Equal(new[] { "floor_to_stand", "wave", "walk", "question" }, Distinct(Run(brain, In(Situation.Asking), 30)));
        Assert.Equal(960, _body.X);
    }

    private BrainStep One(ActorBrain brain, long now) => brain.Tick(In(Situation.Rest), _body, now, Bounds, 0);

    private static string[] AngerMotions => Cfg.Anger.Motions.Select(m => m.Motion).ToArray();

    private static ActorBrain Angry(double chance) =>
        new(Cfg with { Anger = Cfg.Anger with { Chance = chance } }, Data.Behaviors, new Random(1));

    [Fact]
    public void The_third_bonk_in_a_row_can_end_in_anger()
    {
        ActorBrain brain = Angry(1);
        for (int i = 0; i < 2; i++)
        {
            brain.Bonk(10_000 * i);
            Assert.DoesNotContain(One(brain, (10_000 * i) + Cfg.BonkMs + 1).Motion, AngerMotions);
        }

        brain.Bonk(20_000);
        Assert.Equal("bonk", One(brain, 20_100).Motion);
        Assert.Contains(One(brain, 20_000 + Cfg.BonkMs + 1).Motion, AngerMotions);
        Assert.DoesNotContain(One(brain, 20_000 + Cfg.BonkMs + Cfg.Anger.Motions.Max(m => m.Ms) + 1).Motion, AngerMotions);
    }

    [Fact]
    public void Anger_is_a_chance_and_old_bonks_are_forgotten()
    {
        ActorBrain calm = Angry(0);
        for (int i = 0; i < 5; i++)
        {
            calm.Bonk(10_000 * i);
            Assert.DoesNotContain(One(calm, (10_000 * i) + Cfg.BonkMs + 1).Motion, AngerMotions);
        }

        ActorBrain slow = Angry(1);
        long gap = (Cfg.Anger.ResetSec * 1000L) + 1;
        for (int i = 0; i < 5; i++)
        {
            slow.Bonk(gap * i);
            Assert.DoesNotContain(One(slow, (gap * i) + Cfg.BonkMs + 1).Motion, AngerMotions);
        }
    }

    [Fact]
    public void A_resting_character_walks_over_for_a_highfive()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Rest), 0.1);
        brain.Start(B("highfive"), 500, faceLeft: true, _now);
        Assert.Equal((true, false), (brain.Meeting, brain.Waiting));
        Run(brain, In(Situation.Rest), 12);
        Assert.Equal(500, _body.X, 0);
        Assert.Equal((true, true), (brain.Meeting, brain.Waiting));

        brain.Meet();
        BrainStep step = brain.Tick(In(Situation.Rest), _body, _now + 33, Bounds, 0);
        Assert.Equal(("highfive", true), (step.Motion, step.Body.FacingLeft));
        Assert.False(brain.Meeting);
        PlaysFor(new DesktopTimedMotion("highfive", 1600), Run(brain, In(Situation.Rest), 3));
    }

    [Fact]
    public void Work_calls_off_a_meeting()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Rest), 0.1);
        brain.Start(B("highfive"), 500, false, _now);
        Run(brain, In(Situation.Working), 0.1);

        Assert.False(brain.Meeting);
    }

    [Fact]
    public void A_call_waves_once_then_shows_the_call_for_30_seconds_then_wants_attention()
    {
        ActorBrain brain = Brain();
        _body = At(960);
        List<BrainStep> steps = Run(brain, In(Situation.Permission), 31);
        Assert.Equal(new[] { "wave", "alert" }, Distinct(steps));

        Assert.Equal(new[] { "alert", "attention" }, Distinct(Run(brain, In(Situation.Permission), 20)));
        Assert.Equal(960, _body.X);

        Run(brain, In(Situation.Working), 1);
        Assert.Equal(new[] { "floor_to_stand", "wave" }, Distinct(Run(brain, In(Situation.Permission), 1.5)));
    }

    [Fact]
    public void A_permission_call_shows_the_alert()
    {
        // Long enough to finish the wave and walk over.
        List<BrainStep> steps = Run(Brain(), In(Situation.Permission), 20);
        Assert.Equal(("alert", CallBubble.Alert), (steps[^1].Motion, steps[^1].Bubble));
    }

    [Fact]
    public void A_call_on_a_window_waves_there_then_drops_to_the_floor()
    {
        _body = new BodyState(300, 600, BodyMode.Standing, 5, 0, false, null, false);
        ActorBrain brain = Brain();
        BrainStep first = brain.Tick(In(Situation.Asking), _body, 33, Bounds, 0);
        Assert.Equal(("wave", BodyMode.Standing, 600), (first.Motion, first.Body.Mode, first.Body.Y));
        BrainStep next = brain.Tick(In(Situation.Asking), _body, 33 + Cfg.WaveMs, Bounds, 0);
        Assert.Equal((BodyMode.Falling, true), (next.Body.Mode, next.Body.FloorOnly));
    }

    [Fact]
    public void Working_plays_work_floor_and_sometimes_moves_and_comes_back()
    {
        List<BrainStep> steps = Run(Brain(), In(Situation.Working), 200);
        Assert.Equal("stand_to_floor", steps[0].Motion);
        Assert.Contains(steps, s => s.Motion == "walk");
        Assert.Equal("work_floor", steps[^1].Motion);
        Assert.InRange(_body.X, 40, 220);
    }

    [Fact]
    public void Complete_plays_once_then_rests()
    {
        ActorBrain brain = Brain();
        List<BrainStep> steps = Run(brain, In(Situation.Complete), 20);
        string[] played = Cfg.Completes.Concat(Cfg.CompleteVariants.Values.SelectMany(v => v)).Select(m => m.Motion).ToArray();
        Assert.Contains(steps[0].Motion, played);
        Assert.Single(Distinct(steps), played.Contains);
        Assert.True(brain.Resting);
    }

    [Fact]
    public void A_drop_lands_flat_too()
    {
        ActorBrain brain = Brain();
        _body = BodyPhysics.Hold(_body, 500, 300);
        Assert.Equal(new[] { "carried" }, Distinct(Run(brain, In(Situation.Working), 1)));
        _body = BodyPhysics.Release(_body);
        Assert.Equal(new[] { "fall", "splat", "splat_to_stand", "stand_to_floor", "work_floor" }, Distinct(Run(brain, In(Situation.Working), 6)));
    }

    [Fact]
    public void A_vanished_surface_plays_fall_and_no_landing()
    {
        ActorBrain brain = Only("stand");
        _body = At(500) with { Y = 700, OnId = 5 };
        string[] motions = Distinct(Run(brain, In(Situation.Rest), 3));
        Assert.Equal(new[] { "stand", "fall", "stand" }, motions);
    }

    /// <summary>Picks the character up and throws it: a little up and to the right.</summary>
    private void Throw(ActorBrain brain, ActorInput input)
    {
        _body = BodyPhysics.Hold(_body, 500, 900);
        Run(brain, input, 0.1);
        _body = BodyPhysics.Release(_body, 100, -400);
    }

    [Fact]
    public void A_throw_is_carried_up_falls_down_and_ends_in_a_splat()
    {
        ActorBrain brain = Brain();
        Throw(brain, In(Situation.Working));
        List<BrainStep> steps = Run(brain, In(Situation.Working), 6);

        Assert.Equal(new[] { "carried", "fall", "splat", "splat_to_stand", "stand_to_floor", "work_floor" }, Distinct(steps));
        Assert.All(steps, s => Assert.True(s.Motion != "carried" || s.Body.VelocityY < 0));
        foreach (DesktopTimedMotion m in Cfg.Splat)
        {
            Assert.InRange(steps.Count(s => s.Motion == m.Motion), (m.Ms / 33) - 1, (m.Ms / 33) + 1);
        }
    }

    /// <summary>Lets it go and grabs it again before it lands, so many times, then lets go for good.</summary>
    private void Catch(ActorBrain brain, ActorInput input, int times)
    {
        Throw(brain, input);
        for (int i = 0; i < times; i++)
        {
            Assert.DoesNotContain(Run(brain, input, 0.3), s => s.Motion == "splat");
            Throw(brain, input);
        }
    }

    [Fact]
    public void Three_catches_in_the_air_end_in_sobbing_and_then_sulking()
    {
        ActorBrain brain = Brain();
        Catch(brain, In(Situation.Asking), Cfg.Sob.After);
        List<BrainStep> steps = Run(brain, In(Situation.Asking), 12);
        Assert.Equal(new[] { "carried", "fall", "splat", "splat_to_sob", "sob", "sob_to_stand" }, Distinct(steps).Take(6));
        Assert.InRange(steps.Count(s => s.Motion == "sob"), (5400 / 33) - 1, (5400 / 33) + 1);
        Assert.All(steps, s => Assert.Equal(CallBubble.Question, s.Bubble));
        Assert.True(brain.Sulking(_now));

        // The landing starts the count again.
        Catch(brain, In(Situation.Asking), Cfg.Sob.After - 1);
        Assert.DoesNotContain(Run(brain, In(Situation.Asking), 12), s => s.Motion == "sob");
    }

    [Fact]
    public void Throws_that_land_in_between_never_end_in_sobbing()
    {
        ActorBrain brain = Brain();
        for (int i = 0; i < 6; i++)
        {
            Throw(brain, In(Situation.Working));
            Assert.Contains(Run(brain, In(Situation.Working), 1.5), s => s.Motion == "splat");
        }

        Assert.DoesNotContain(Run(brain, In(Situation.Working), 5), s => s.Motion == "sob");
        Assert.False(brain.Sulking(_now));
    }

    [Fact]
    public void Grabbing_it_out_of_a_fall_of_its_own_is_not_a_catch()
    {
        ActorBrain brain = Brain();
        _body = At(500) with { Y = 700, Mode = BodyMode.Falling };
        Run(brain, In(Situation.Working), 0.1);
        Catch(brain, In(Situation.Working), Cfg.Sob.After - 1);
        Assert.DoesNotContain(Run(brain, In(Situation.Working), 12), s => s.Motion == "sob");
    }

    [Fact]
    public void A_landing_during_a_previewed_motion_still_ends_the_count()
    {
        ActorBrain brain = Brain();
        brain.Preview("play_piano");
        for (int i = 0; i <= Cfg.Sob.After; i++)
        {
            Throw(brain, In(Situation.Working));
            Run(brain, In(Situation.Working), 1.5);
        }

        brain.Preview(null);
        Assert.DoesNotContain(Run(brain, In(Situation.Working), 12), s => s.Motion == "sob");
        Assert.False(brain.Sulking(_now));
    }

    [Theory]
    [InlineData("pet")]
    [InlineData("bonk")]
    [InlineData("eat")]
    [InlineData("carried")]
    public void Another_reaction_drops_the_rest_of_the_landing(string reaction)
    {
        ActorBrain brain = Brain();
        Catch(brain, In(Situation.Working), Cfg.Sob.After);
        Assert.Equal("splat", Run(brain, In(Situation.Working), 1.5)[^1].Motion);
        switch (reaction)
        {
            case "pet":
                brain.Pet(_now);
                break;
            case "bonk":
                brain.Bonk(_now);
                break;
            case "eat":
                brain.Eat(_now);
                break;
            default:
                _body = BodyPhysics.Hold(_body, 500, 900);
                break;
        }

        Assert.Equal(reaction, Run(brain, In(Situation.Working), 0.1)[^1].Motion);
        bool dropped = _body.Mode == BodyMode.Held;
        _body = dropped ? BodyPhysics.Release(_body) : _body;
        // Dropped again it lands anew, but without the sobbing.
        Assert.DoesNotContain(Run(brain, In(Situation.Working), 12), s => Cfg.Sob.Motions.Any(m => m.Motion == s.Motion && !(dropped && m.Motion == "splat")));
        Assert.False(brain.Sulking(_now));
    }

    /// <summary>Bonked until angry, and the anger motion is over.</summary>
    private ActorBrain Sulky(string rest = "stand")
    {
        ActorBrain brain = new(Cfg with { Anger = Cfg.Anger with { After = 1, Chance = 1, Motions = new[] { Cfg.Anger.Motions[0] } } },
            Only(Idle(rest)), new Random(1));
        brain.Bonk(_now);
        Run(brain, In(Situation.Rest), ((Cfg.BonkMs + Cfg.Anger.Motions[0].Ms) / 1000.0) - 0.2);
        Assert.False(brain.Sulking(_now));
        Run(brain, In(Situation.Rest), 1.5);
        Assert.True(brain.Sulking(_now));
        return brain;
    }

    [Fact]
    public void Sulking_ends_with_a_pet_a_snack_or_time_but_not_with_a_bonk()
    {
        ActorBrain petted = Sulky();
        petted.Pet(_now);
        Assert.False(petted.Sulking(_now));

        ActorBrain fed = Sulky();
        fed.Eat(_now);
        Assert.False(fed.Sulking(_now));

        ActorBrain left = Sulky();
        left.Bonk(_now);
        Assert.True(left.Sulking(_now));

        ActorBrain waited = Sulky();
        Assert.Equal(new[] { "stand" }, Distinct(Run(waited, In(Situation.Rest), Cfg.Sulk.Sec - 5)));
        Assert.True(waited.Sulking(_now));
        Run(waited, In(Situation.Rest), 10);
        Assert.False(waited.Sulking(_now));
    }

    [Fact]
    public void Sulking_at_a_click_plays_the_motion_once()
    {
        ActorBrain brain = Sulky("sit");
        Run(brain, In(Situation.Rest), 1);
        brain.Pout(_now);
        List<BrainStep> steps = Run(brain, In(Situation.Rest), 5);
        Assert.Equal(new[] { "sulk", "stand_to_sit", "sit" }, Distinct(steps));
        Assert.InRange(steps.Count(s => s.Motion == "sulk"), (Cfg.Sulk.Ms / 33) - 1, (Cfg.Sulk.Ms / 33) + 1);
        Assert.True(brain.Sulking(_now));

        // A pet or a pick up ends it early.
        brain.Pout(_now);
        brain.Pet(_now);
        Assert.DoesNotContain(Run(brain, In(Situation.Rest), 4), s => s.Motion == "sulk");
    }

    private void PlaysFor(DesktopTimedMotion motion, IEnumerable<BrainStep> steps) =>
        Assert.InRange(steps.Count(s => s.Motion == motion.Motion), (motion.Ms / 33) - 1, (motion.Ms / 33) + 1);

    [Fact]
    public void Every_completion_anger_and_thanks_motion_plays_for_its_own_time()
    {
        foreach (DesktopTimedMotion m in Cfg.Completes.Concat(Cfg.CompleteVariants.Values.SelectMany(v => v)))
        {
            ActorBrain brain = new(Cfg with
            {
                Completes = new[] { m },
                CompleteVariants = new Dictionary<string, IReadOnlyList<DesktopTimedMotion>>(),
            }, Only(Idle("stand")), new Random(1));
            PlaysFor(m, Run(brain, In(Situation.Complete), 5));
        }

        foreach (DesktopTimedMotion m in Cfg.Anger.Motions)
        {
            ActorBrain brain = new(Cfg with { Anger = Cfg.Anger with { After = 1, Chance = 1, Motions = new[] { m } } }, Data.Behaviors, new Random(1));
            brain.Bonk(_now);
            PlaysFor(m, Run(brain, In(Situation.Working), 8));
        }

        // The way down to a sitting one does not count.
        foreach (DesktopTimedMotion m in Cfg.Thanks)
        {
            ActorBrain brain = new(Cfg with { Thanks = new[] { m } }, Data.Behaviors, new Random(1));
            brain.Eat(_now);
            PlaysFor(m, Run(brain, In(Situation.Working), 12));
        }
    }

    [Fact]
    public void A_picked_cheer_is_one_of_its_variants_half_each()
    {
        var seen = new List<string>();
        for (int seed = 0; seed < 400; seed++)
        {
            ActorBrain brain = new(Cfg with { Completes = Cfg.Completes.Where(m => m.Motion == "cheer").ToArray() }, Data.Behaviors, new Random(seed));
            seen.Add(Run(brain, In(Situation.Complete), 0.05)[0].Motion);
        }

        Assert.Equal(new[] { "cheer", "cheer_jump" }, seen.Distinct().OrderBy(m => m, StringComparer.Ordinal));
        Assert.InRange(seen.Count(m => m == "cheer_jump"), 150, 250);
    }

    [Fact]
    public void Rest_uses_only_the_data_actions()
    {
        string[] actions = Data.Behaviors.Behaviors.Where(b => b.Idle).Select(b => b.Steps[0].Motion ?? "walk").ToArray();
        string[] allowed = actions.Concat(Cfg.Transitions.Values.Select(t => t.Enter)).ToArray();
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 100; seed++)
        {
            _body = At(900);
            foreach (BrainStep s in Run(Brain(seed: seed), In(Situation.Rest, null), 20))
            {
                seen.Add(s.Motion);
            }
        }

        Assert.DoesNotContain("sleep", seen);
        Assert.Subset(allowed.Concat(Cfg.Transitions.Values.Select(t => t.Exit)).ToHashSet(), seen);
        Assert.Subset(seen, actions.ToHashSet());
    }

    [Fact]
    public void Pet_and_bonk_play_for_their_time()
    {
        ActorBrain brain = Brain();
        brain.Pet(0);
        Assert.Equal("pet", Run(brain, In(Situation.Working), 1)[^1].Motion);
        Assert.Equal("work_floor", Run(brain, In(Situation.Working), 3)[^1].Motion);
        brain.Bonk(_now);
        Assert.Equal("bonk", Run(brain, In(Situation.Working), 2.5)[^1].Motion);
        Assert.Equal("work_floor", Run(brain, In(Situation.Working), 2)[^1].Motion);
    }

    private static ActorBrain Only(string motion) => new(Cfg, Only(Idle(motion)), new Random(1));

    [Fact]
    public void Sitting_down_and_getting_up_are_played_in_between()
    {
        ActorBrain brain = Only("sit");
        Assert.Equal(new[] { "stand_to_sit", "sit" }, Distinct(Run(brain, In(Situation.Rest), 3)));

        // A call waits for the character to get up, then waves in full.
        List<BrainStep> call = Run(brain, In(Situation.Asking), 4);
        Assert.Equal(new[] { "sit_to_stand", "wave", "walk" }, Distinct(call));
        Assert.InRange(call.Count(s => s.Motion == "wave"), (Cfg.WaveMs / 33) - 1, (Cfg.WaveMs / 33) + 1);
        Assert.Equal(100, call.Last(s => s.Motion == "wave").Body.X, 0);
    }

    [Fact]
    public void Floor_work_is_left_before_walking_and_the_walk_is_kept()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Working), 2);
        List<BrainStep> steps = Run(brain, In(Situation.Working), 200);
        Assert.Equal(new[] { "work_floor", "floor_to_stand", "walk" }, Distinct(steps).Take(3));
        Assert.InRange(_body.X, 40, 220);
    }

    /// <summary>What the stage does when another one's work is done.</summary>
    private void Clap(ActorBrain brain)
    {
        foreach (DesktopBehavior b in Data.Behaviors.Behaviors.Where(b => b.Start.On == "finished" && brain.Fits(b)))
        {
            brain.Start(b, _body.X, false, _now);
        }
    }

    [Fact]
    public void A_resting_character_claps_standing_or_sitting_but_not_asleep()
    {
        ActorBrain standing = Only("stand");
        Run(standing, In(Situation.Rest), 1);
        Clap(standing);
        List<BrainStep> clap = Run(standing, In(Situation.Rest), 4);
        Assert.Equal(new[] { "clap_stand_init", "clap_stand", "stand" }, Distinct(clap));
        PlaysFor(new DesktopTimedMotion("clap_stand_init", 500), clap);
        PlaysFor(new DesktopTimedMotion("clap_stand", 2400), clap);

        ActorBrain sitting = Only("sit");
        Run(sitting, In(Situation.Rest), 2);
        Clap(sitting);
        Assert.Equal(new[] { "clap_sit_init", "clap_sit", "sit" }, Distinct(Run(sitting, In(Situation.Rest), 4)));

        ActorBrain asleep = Only("sleep");
        Run(asleep, In(Situation.Rest), 2);
        Clap(asleep);
        Assert.Equal(new[] { "sleep" }, Distinct(Run(asleep, In(Situation.Rest), 4)));
    }

    [Fact]
    public void Humming_is_done_sitting()
    {
        ActorBrain brain = Only("sit");
        Run(brain, In(Situation.Rest), 61);
        ActorBrain hum = new(Cfg, Only(Idle("sit", 2), Idle("hum_sit", 2)), new Random(1));
        string[] motions = Distinct(Run(hum, In(Situation.Rest), 60));
        Assert.Contains("hum_sit", motions);
        Assert.Contains("sit", motions);
        Assert.Single(motions, m => m == "stand_to_sit");
        Assert.DoesNotContain("sit_to_stand", motions);
    }

    [Fact]
    public void Stretching_is_only_done_by_a_sitting_character()
    {
        DesktopBehavior stretch = B("stretch");
        Assert.Equal("sit", stretch.When!.Pose);
        ActorBrain brain = new(Cfg, Only(Idle("stand", 2), Idle("sit", 2), stretch with { Start = new BehaviorStart(3) }), new Random(1));
        string[] motions = Distinct(Run(brain, In(Situation.Rest), 600));

        Assert.Contains("stretch", motions);
        for (int i = 0; i < motions.Length; i++)
        {
            if (motions[i] == "stretch")
            {
                Assert.Contains(motions[i - 1], new[] { "sit", "stretch" });
            }
        }
    }

    [Fact]
    public void A_previewed_motion_is_held_until_it_is_cleared_or_a_call_comes()
    {
        ActorBrain brain = Brain();
        brain.Preview("play_piano");
        Assert.Equal(new[] { "play_piano" }, Distinct(Run(brain, In(Situation.Working), 200)));
        brain.Preview(null);
        Assert.Equal("work_floor", Run(brain, In(Situation.Working), 2)[^1].Motion);

        brain.Preview("play_piano");
        Run(brain, In(Situation.Working), 1);
        Assert.Equal("wave", Run(brain, In(Situation.Asking), 0.5)[^1].Motion);
        Assert.NotEqual("play_piano", Run(brain, In(Situation.Working), 1)[^1].Motion);
    }

    [Fact]
    public void A_snack_is_eaten()
    {
        ActorBrain brain = Brain();
        brain.Eat(_now);
        string[] motions = Distinct(Run(brain, In(Situation.Working), 12));
        Assert.Equal("eat", motions[0]);
        Assert.Contains(motions[1], Cfg.EatAfter.Select(a => a.Motion));
        Assert.Contains(motions, m => Cfg.Thanks.Any(t => t.Motion == m));
        Assert.Equal("work_floor", motions[^1]);
    }

    [Fact]
    public void Eating_ends_with_one_of_the_data_endings_for_its_own_time()
    {
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 100; seed++)
        {
            _now = 0;
            ActorBrain brain = Brain(seed);
            brain.Eat(0);
            List<BrainStep> steps = Run(brain, In(Situation.Working), 8);
            DesktopTimedMotion ending = Cfg.EatAfter.Single(a => a.Motion == Distinct(steps)[1]);
            Assert.InRange(steps.Count(s => s.Motion == "eat"), (Cfg.EatMs / 33) - 1, (Cfg.EatMs / 33) + 1);
            Assert.InRange(steps.Count(s => s.Motion == ending.Motion), (ending.Ms / 33) - 1, (ending.Ms / 33) + 1);
            seen.Add(ending.Motion);
        }

        Assert.Equal(Cfg.EatAfter.Select(a => a.Motion).ToHashSet(), seen);
    }

    [Fact]
    public void A_pet_or_a_pick_up_while_eating_drops_the_ending()
    {
        ActorBrain petted = Brain();
        petted.Eat(0);
        Run(petted, In(Situation.Working), 1);
        petted.Pet(_now);
        Assert.DoesNotContain(Run(petted, In(Situation.Working), 12), s => Cfg.EatAfter.Any(a => a.Motion == s.Motion));

        _now = 0;
        ActorBrain lifted = Brain();
        lifted.Eat(0);
        Run(lifted, In(Situation.Working), 1);
        _body = BodyPhysics.Hold(_body, 500, 300);
        Run(lifted, In(Situation.Working), 0.1);
        _body = BodyPhysics.Release(_body);
        Assert.DoesNotContain(Run(lifted, In(Situation.Working), 12), s => Cfg.EatAfter.Any(a => a.Motion == s.Motion));
    }

    [Fact]
    public void A_chat_is_dropped_by_work_and_turns_a_resting_one()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Working), 1);
        Assert.False(brain.Resting);
        brain.Start(B("chat"), _body.X, true, _now);
        Assert.Equal("work_floor", Run(brain, In(Situation.Working), 1)[^1].Motion);

        Run(brain, In(Situation.Rest, null), 1);
        brain.Start(B("chat"), _body.X, true, _now);
        Run(brain, In(Situation.Rest, null), 1);
        brain.Meet();
        BrainStep step = Run(brain, In(Situation.Rest, null), 1)[^1];
        Assert.Equal(("talk", true), (step.Motion, step.Body.FacingLeft));
    }

    [Theory]
    [InlineData("pet", "pet")]
    [InlineData("call", "wave")]
    [InlineData("work", "stand_to_floor")]
    [InlineData("complete", null)]
    [InlineData("lift", "carried")]
    public void Anything_above_ends_a_data_behaviour_for_good(string what, string? motion)
    {
        foreach (string id in new[] { "highfive", "chat", "clap_stand", "cheer_worker", "sing_clap_stand" })
        {
            _body = At(500);
            ActorBrain brain = Only("stand");
            Run(brain, In(Situation.Rest), 0.5);
            brain.Start(B(id), B(id).With is null ? 500 : 560, false, _now);
            string[] own = Distinct(Run(brain, In(Situation.Rest), 0.3));
            Assert.DoesNotContain("stand", own);

            Situation then = what switch { "call" => Situation.Asking, "work" => Situation.Working, "complete" => Situation.Complete, _ => Situation.Rest };
            if (what == "pet")
            {
                brain.Pet(_now);
            }
            else if (what == "lift")
            {
                _body = BodyPhysics.Hold(_body, 500, 1000);
            }

            List<BrainStep> after = Run(brain, In(then), 0.1);
            Assert.False(brain.Meeting);
            _body = _body.Mode == BodyMode.Held ? BodyPhysics.Release(_body) : _body;

            // A walk begun before work starts is finished first.
            string[] motions = Distinct(after.Concat(Run(brain, In(then), 8))).SkipWhile(m => m == "walk").ToArray();
            string[] completes = Cfg.Completes.Concat(Cfg.CompleteVariants["cheer"]).Select(m => m.Motion).ToArray();
            Assert.Contains(motions[0], motion is null ? completes : new[] { motion });
            Assert.Empty(motions.Skip(1).Intersect(own.Except(new[] { "walk" })));
        }
    }

    [Fact]
    public void Clapping_on_the_side_keeps_the_seat_and_a_chat_does_not()
    {
        ActorBrain brain = new(Cfg, Only(Idle("sit", 60)), new Random(1));
        Run(brain, In(Situation.Rest), 2);
        brain.Start(B("clap_sit"), _body.X, false, _now);
        Assert.Equal(new[] { "clap_sit_init", "clap_sit", "sit" }, Distinct(Run(brain, In(Situation.Rest), 4)));
        brain.Start(B("chat"), _body.X, false, _now);
        Assert.Equal(new[] { "sit_to_stand", "stand" }, Distinct(Run(brain, In(Situation.Rest), 1)));
        brain.Meet();
        Assert.Equal(new[] { "talk", "stand_to_sit", "sit" }, Distinct(Run(brain, In(Situation.Rest), 8)));
    }

    [Theory]
    [InlineData("sing_clap_stand", "clap_stand", 1200)]
    [InlineData("sing_cheer", "cheer", 1800)]
    [InlineData("sing_clap_sit", "clap_sit", 1200)]
    public void A_held_motion_goes_on_until_its_cause_ends_and_stops_on_a_whole_round(string id, string motion, int unit)
    {
        ActorBrain brain = Only("stand");
        Run(brain, In(Situation.Rest), 0.5);
        brain.Start(B(id), _body.X, false, _now);
        List<BrainStep> steps = Run(brain, In(Situation.Rest), 20.3);
        Assert.False(brain.Free(_now));
        brain.CauseEnded();
        steps.AddRange(Run(brain, In(Situation.Rest), 4));

        string[] before = B(id).Steps.Where(s => s.Motion is not null && !s.While).Select(s => s.Motion!).ToArray();
        string[] seat = motion == "clap_sit" ? new[] { "stand_to_sit" } : System.Array.Empty<string>();
        Assert.Equal(seat.Concat(before).Append(motion), Distinct(steps).Take(seat.Length + before.Length + 1));
        Assert.Single(Distinct(steps), motion);

        // A whole number of rounds: none cut off, and no further one after the end.
        double rounds = steps.Count(s => s.Motion == motion) * 33.0 / unit;
        Assert.InRange(rounds, Math.Round(rounds) - 0.04, Math.Round(rounds) + 0.04);
        Assert.InRange(rounds * unit, 19_000, 20_300 + unit);
        Assert.All(before, m => PlaysFor(new DesktopTimedMotion(m, 500), steps));
    }

    [Fact]
    public void One_on_its_way_gives_up_when_the_cause_ends()
    {
        ActorBrain brain = Only("stand");
        Run(brain, In(Situation.Rest), 0.5);
        brain.Start(B("sing_cheer"), 900, false, _now);
        Assert.Equal(new[] { "walk" }, Distinct(Run(brain, In(Situation.Rest), 2)));
        brain.CauseEnded();
        Assert.False(brain.Reacting);
        Assert.Equal(new[] { "stand" }, Distinct(Run(brain, In(Situation.Rest), 3)));
        Assert.InRange(_body.X, 200, 240);
    }

    [Fact]
    public void Every_repeated_motion_is_a_new_round()
    {
        ActorBrain brain = Only("stand");
        Run(brain, In(Situation.Rest), 0.5);
        int before = brain.Round;
        brain.Start(B("sing_cheer"), _body.X, false, _now);
        Run(brain, In(Situation.Rest), 1.8 * 3.5);
        Assert.Equal(before + 4, brain.Round);
    }

    [Fact]
    public void A_motion_is_repeated_the_given_number_of_times()
    {
        var nods = new DesktopBehavior("nods", new BehaviorStart(On: "finished"), new BehaviorStep[] { new("nod", 1400, Times: new[] { 3, 3 }) });
        ActorBrain brain = Only("stand");
        Run(brain, In(Situation.Rest), 0.5);
        int before = brain.Round;
        brain.Start(nods, _body.X, false, _now);
        List<BrainStep> steps = Run(brain, In(Situation.Rest), 6);
        Assert.Equal(new[] { "nod", "stand" }, Distinct(steps));
        PlaysFor(new DesktopTimedMotion("nod", 4200), steps);
        Assert.Equal(before + 3, brain.Round);
    }

    [Fact]
    public void A_held_motion_ends_after_its_rounds_though_the_cause_goes_on()
    {
        var held = new DesktopBehavior("held", new BehaviorStart(On: "motion", Of: "sing"),
            new BehaviorStep[] { new("clap_stand", 1200, While: true, Times: new[] { 3, 3 }) });
        ActorBrain brain = Only("stand");
        Run(brain, In(Situation.Rest), 0.5);
        brain.Start(held, _body.X, false, _now);
        List<BrainStep> steps = Run(brain, In(Situation.Rest), 3.5);
        Assert.Equal("clap_stand", steps[^1].Motion);

        // Free for the next one at the end of the third round, not before.
        Assert.False(brain.Free(_now));
        Assert.True(brain.Free(_now + 150));
        steps.AddRange(Run(brain, In(Situation.Rest), 2));
        Assert.Equal(new[] { "clap_stand", "stand" }, Distinct(steps));
        PlaysFor(new DesktopTimedMotion("clap_stand", 3600), steps);

        // The end of the cause still ends it sooner.
        brain.Start(held, _body.X, false, _now);
        Run(brain, In(Situation.Rest), 0.5);
        brain.CauseEnded();
        List<BrainStep> cut = Run(brain, In(Situation.Rest), 3);
        Assert.Equal(new[] { "clap_stand", "stand" }, Distinct(cut));
        Assert.InRange(cut.Count(s => s.Motion == "clap_stand") * 33, 600, 760);
    }

    [Fact]
    public void An_idle_motion_lasts_its_time_from_the_end_of_the_change_of_posture()
    {
        var hum = new DesktopBehavior("hum", new BehaviorStart(1), new BehaviorStep[] { new("hum_sit", 2000, Times: new[] { 2, 2 }) });
        ActorBrain brain = new(Cfg, Only(hum), new Random(1));
        List<BrainStep> steps = Run(brain, In(Situation.Rest), 4.4);
        Assert.Equal(new[] { "stand_to_sit", "hum_sit" }, Distinct(steps));

        // Sitting down, then two whole rounds: the next one has not begun.
        Assert.Equal(2, brain.Round);
        Run(brain, In(Situation.Rest), 0.4);
        Assert.Equal(3, brain.Round);
    }

    [Fact]
    public void A_partner_that_was_walking_stops_and_waits()
    {
        BehaviorsConfig walk = Only(new DesktopBehavior("walk", new BehaviorStart(1), new BehaviorStep[] { new(Walk: true, Sec: new[] { 8, 8 }) }));
        ActorBrain brain = new(Cfg, walk, new Random(1));
        Assert.Equal("walk", Run(brain, In(Situation.Rest), 0.5)[^1].Motion);
        double x = _body.X;
        brain.Start(B("highfive"), x, false, _now);
        Assert.Equal(new[] { "stand" }, Distinct(Run(brain, In(Situation.Rest), 3)));
        Assert.Equal((x, true), (_body.X, brain.Waiting));

        brain.CallOff();
        Assert.Equal("walk", Run(brain, In(Situation.Rest), 0.1)[^1].Motion);
    }

    [Fact]
    public void The_steps_of_a_behaviour_follow_each_other()
    {
        DesktopBehavior three = new("three", new BehaviorStart(1), new BehaviorStep[]
        {
            new("nod", Ms: 1400), new(Walk: true, Sec: new[] { 2, 2 }), new("sit", Sec: new[] { 3, 3 }),
        });
        ActorBrain brain = new(Cfg, Only(three), new Random(1));
        Assert.Equal(new[] { "nod", "walk", "stand_to_sit", "sit", "sit_to_stand", "nod" }, Distinct(Run(brain, In(Situation.Rest), 8)));
    }
}
