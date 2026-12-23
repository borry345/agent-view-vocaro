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
    private static readonly DesktopConfig Cfg = AgentView.Data.GameDataLoader.Load(string.Empty).Data.Desktop;
    private static readonly DesktopBounds Bounds = new(0, 0, 1920, 1040);
    private static readonly Surface[] Floor = { new(0, 1920, 1040, 0) };
    private static readonly PhysicsConfig Physics = new(1600, 1200, 60);

    private long _now;
    private BodyState _body = At(100);

    private static BodyState At(double x) => new(x, 1040, BodyMode.Standing, 0, 0, false, null, false);

    private static ActorInput In(Situation s, string? sid = "s1") => new("hatsune_miku", "hatsune_miku", s, sid, null, null);

    private static ActorBrain Brain(int seed = 1) => new(Cfg, new Random(seed));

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

    private static ActorBrain Angry(double chance) =>
        new(Cfg with { Anger = Cfg.Anger with { Chance = chance } }, new Random(1));

    [Fact]
    public void The_third_bonk_in_a_row_can_end_in_anger()
    {
        ActorBrain brain = Angry(1);
        for (int i = 0; i < 2; i++)
        {
            brain.Bonk(10_000 * i);
            Assert.DoesNotContain(One(brain, (10_000 * i) + Cfg.BonkMs + 1).Motion, Cfg.Anger.Motions);
        }

        brain.Bonk(20_000);
        Assert.Equal("bonk", One(brain, 20_100).Motion);
        Assert.Contains(One(brain, 20_000 + Cfg.BonkMs + 1).Motion, Cfg.Anger.Motions);
        Assert.DoesNotContain(One(brain, 20_000 + Cfg.BonkMs + Cfg.Anger.Ms + 1).Motion, Cfg.Anger.Motions);
    }

    [Fact]
    public void Anger_is_a_chance_and_old_bonks_are_forgotten()
    {
        ActorBrain calm = Angry(0);
        for (int i = 0; i < 5; i++)
        {
            calm.Bonk(10_000 * i);
            Assert.DoesNotContain(One(calm, (10_000 * i) + Cfg.BonkMs + 1).Motion, Cfg.Anger.Motions);
        }

        ActorBrain slow = Angry(1);
        long gap = (Cfg.Anger.ResetSec * 1000L) + 1;
        for (int i = 0; i < 5; i++)
        {
            slow.Bonk(gap * i);
            Assert.DoesNotContain(One(slow, (gap * i) + Cfg.BonkMs + 1).Motion, Cfg.Anger.Motions);
        }
    }

    [Fact]
    public void A_resting_character_walks_over_for_a_highfive()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Rest), 0.1);
        brain.Meet(500);
        Assert.True(brain.Meeting);
        Run(brain, In(Situation.Rest), 12);
        Assert.Equal(500, _body.X, 0);

        brain.Highfive(faceLeft: true, _now);
        BrainStep step = brain.Tick(In(Situation.Rest), _body, _now + 33, Bounds, 0);
        Assert.Equal(("highfive", true), (step.Motion, step.Body.FacingLeft));
        Assert.False(brain.Meeting);
    }

    [Fact]
    public void Work_calls_off_a_meeting()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Rest), 0.1);
        brain.Meet(500);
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
        Assert.Contains(steps[0].Motion, Cfg.Completes);
        Assert.Single(Distinct(steps), Cfg.Completes.Contains);
        Assert.True(brain.Resting);
    }

    [Fact]
    public void Release_plays_carried_then_react_then_the_situation()
    {
        ActorBrain brain = Brain();
        _body = BodyPhysics.Hold(_body, 500, 300);
        Assert.Equal(new[] { "carried" }, Distinct(Run(brain, In(Situation.Working), 1)));
        _body = BodyPhysics.Release(_body);
        Assert.Equal(new[] { "carried", "react", "stand_to_floor", "work_floor" }, Distinct(Run(brain, In(Situation.Working), 4)));
    }

    [Fact]
    public void Rest_uses_only_the_data_actions()
    {
        string[] actions = Cfg.Rest.Select(r => r.Action).ToArray();
        string[] allowed = actions.Concat(Cfg.Transitions.Values.Select(t => t.Enter)).ToArray();
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 100; seed++)
        {
            _body = At(900);
            foreach (BrainStep s in Run(Brain(seed: seed), In(Situation.Rest, null), 2))
            {
                seen.Add(s.Motion);
            }
        }

        Assert.Subset(allowed.ToHashSet(), seen);
        Assert.Subset(seen, Cfg.Rest.Where(r => r.While is null).Select(r => r.Action).ToHashSet());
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

    private static ActorBrain Only(string action) =>
        new(Cfg with { Rest = new[] { new DesktopRestAction(action, 1, new[] { 60, 60 }) } }, new Random(1));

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

    [Fact]
    public void A_resting_character_claps_standing_or_sitting_but_not_asleep()
    {
        ActorBrain standing = Only("stand");
        Run(standing, In(Situation.Rest), 1);
        standing.Clap(_now);
        Assert.Equal(new[] { "clap_stand_init", "clap_stand", "stand" }, Distinct(Run(standing, In(Situation.Rest), 4)));

        ActorBrain sitting = Only("sit");
        Run(sitting, In(Situation.Rest), 2);
        sitting.Clap(_now);
        Assert.Equal(new[] { "clap_sit_init", "clap_sit", "sit" }, Distinct(Run(sitting, In(Situation.Rest), 4)));

        ActorBrain asleep = Only("sleep");
        Run(asleep, In(Situation.Rest), 2);
        asleep.Clap(_now);
        Assert.Equal(new[] { "sleep" }, Distinct(Run(asleep, In(Situation.Rest), 4)));
    }

    [Fact]
    public void Humming_is_done_sitting()
    {
        ActorBrain brain = Only("sit");
        Run(brain, In(Situation.Rest), 61);
        ActorBrain hum = new(Cfg with { Rest = new[] { new DesktopRestAction("sit", 1, new[] { 2, 2 }), new DesktopRestAction("hum_sit", 1, new[] { 2, 2 }) } }, new Random(1));
        string[] motions = Distinct(Run(hum, In(Situation.Rest), 60));
        Assert.Contains("hum_sit", motions);
        Assert.Contains("sit", motions);
        Assert.Single(motions, m => m == "stand_to_sit");
        Assert.DoesNotContain("sit_to_stand", motions);
    }

    [Fact]
    public void Stretching_is_only_done_by_a_sitting_character()
    {
        DesktopRestAction stretch = Cfg.Rest.Single(r => r.Action == "stretch");
        Assert.Equal("sit", stretch.While);
        ActorBrain brain = new(Cfg with
        {
            Rest = new[]
            {
                new DesktopRestAction("stand", 1, new[] { 2, 2 }), new DesktopRestAction("sit", 1, new[] { 2, 2 }),
                stretch with { Weight = 3, Sec = new[] { 2, 2 } },
            },
        }, new Random(1));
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
        Assert.Contains(motions, Cfg.Thanks.Contains);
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
    public void Social_is_taken_only_while_resting()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Working), 1);
        brain.Social("talk", true, _now);
        Assert.Equal("work_floor", Run(brain, In(Situation.Working), 1)[^1].Motion);

        Run(brain, In(Situation.Rest, null), 1);
        brain.Social("talk", true, _now);
        BrainStep step = Run(brain, In(Situation.Rest, null), 1)[^1];
        Assert.Equal(("talk", true), (step.Motion, step.Body.FacingLeft));
    }
}
