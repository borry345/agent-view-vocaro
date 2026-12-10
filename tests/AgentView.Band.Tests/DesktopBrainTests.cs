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

    private static ActorInput In(Situation s, string? sid = "s1") => new("miku", "miku", s, sid, null, null);

    private static ActorBrain Brain(ISet<string>? called = null, int seed = 1) => new(Cfg, new Random(seed), called ?? new HashSet<string>());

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
    public void First_call_walks_to_the_bottom_center_waves_once_then_repeats()
    {
        var called = new HashSet<string>();
        ActorBrain brain = Brain(called);
        List<BrainStep> steps = Run(brain, In(Situation.Asking), 30);

        Assert.Equal(new[] { "walk", "wave", "question" }, Distinct(steps));
        Assert.Equal(960, _body.X);
        Assert.All(steps, s => Assert.Equal(CallBubble.Question, s.Bubble));
        Assert.Contains("s1", called);

        _body = At(100);
        Assert.Equal(new[] { "question" }, Distinct(Run(brain, In(Situation.Asking), 5)));
    }

    [Fact]
    public void A_permission_call_shows_the_alert()
    {
        List<BrainStep> steps = Run(Brain(new HashSet<string> { "s1" }), In(Situation.Permission), 1);
        Assert.Equal(("alert", CallBubble.Alert), (steps[^1].Motion, steps[^1].Bubble));
    }

    [Fact]
    public void A_first_call_on_a_window_drops_to_the_floor_first()
    {
        _body = new BodyState(300, 600, BodyMode.Standing, 5, 0, false, null, false);
        ActorBrain brain = Brain();
        BrainStep first = brain.Tick(In(Situation.Asking), _body, 33, Bounds, 0);
        Assert.Equal((BodyMode.Falling, true), (first.Body.Mode, first.Body.FloorOnly));
    }

    [Fact]
    public void Working_plays_floor_work_and_sometimes_moves_and_comes_back()
    {
        List<BrainStep> steps = Run(Brain(), In(Situation.Working), 200);
        Assert.Equal("floor_work", steps[0].Motion);
        Assert.Contains(steps, s => s.Motion == "walk");
        Assert.Equal("floor_work", steps[^1].Motion);
        Assert.InRange(_body.X, 40, 220);
    }

    [Fact]
    public void Complete_plays_once_then_rests()
    {
        ActorBrain brain = Brain();
        List<BrainStep> steps = Run(brain, In(Situation.Complete), 20);
        Assert.Equal("complete", steps[0].Motion);
        Assert.Single(Distinct(steps), m => m == "complete");
        Assert.True(brain.Resting);
    }

    [Fact]
    public void Release_plays_carried_then_react_then_the_situation()
    {
        ActorBrain brain = Brain();
        _body = BodyPhysics.Hold(_body, 500, 300);
        Assert.Equal(new[] { "carried" }, Distinct(Run(brain, In(Situation.Working), 1)));
        _body = BodyPhysics.Release(_body);
        Assert.Equal(new[] { "carried", "react", "floor_work" }, Distinct(Run(brain, In(Situation.Working), 4)));
    }

    [Fact]
    public void Rest_uses_only_the_data_actions()
    {
        string[] allowed = Cfg.Rest.Select(r => r.Action).ToArray();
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
        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public void Pet_and_bonk_play_for_their_time()
    {
        ActorBrain brain = Brain();
        brain.Pet(0);
        Assert.Equal("pet", Run(brain, In(Situation.Working), 1)[^1].Motion);
        Assert.Equal("floor_work", Run(brain, In(Situation.Working), 1)[^1].Motion);
        brain.Bonk(_now);
        Assert.Equal("bonk", Run(brain, In(Situation.Working), 2.5)[^1].Motion);
        Assert.Equal("floor_work", Run(brain, In(Situation.Working), 1)[^1].Motion);
    }

    [Fact]
    public void Social_is_taken_only_while_resting()
    {
        ActorBrain brain = Brain();
        Run(brain, In(Situation.Working), 1);
        brain.Social("talk", true, _now);
        Assert.Equal("floor_work", Run(brain, In(Situation.Working), 1)[^1].Motion);

        Run(brain, In(Situation.Rest, null), 1);
        brain.Social("talk", true, _now);
        BrainStep step = Run(brain, In(Situation.Rest, null), 1)[^1];
        Assert.Equal(("talk", true), (step.Motion, step.Body.FacingLeft));
    }
}
