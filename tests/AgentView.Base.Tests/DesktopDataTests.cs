using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>TA23-2: desktop.json and behaviors.json are loaded with the other data files.</summary>
public sealed class DesktopDataTests
{
    [Fact]
    public void Desktop_defaults_TA23_2()
    {
        using var temp = new TempDirectory();
        var (data, issues) = GameDataLoader.Load(temp.Path);

        Assert.Empty(issues);
        Assert.Equal(30, data.Desktop.FramesPerSec);
        Assert.Equal("work_floor", data.Desktop.Motions["working"]);
        Assert.Contains(DataFiles.Desktop, DataFiles.All);

        // Asleep is a posture of its own already, though no behaviour uses it yet.
        Assert.Contains("sleep", data.Desktop.Transitions["sleep"].Motions);
        Assert.Contains("sleep", data.Desktop.Sink.Keys);
    }

    [Fact]
    public void Behaviour_defaults_TA23_2()
    {
        using var temp = new TempDirectory();
        IReadOnlyList<DesktopBehavior> all = GameDataLoader.Load(temp.Path).Data.Behaviors.Behaviors;

        Assert.Contains(DataFiles.Behaviors, DataFiles.All);
        Assert.Equal(new[]
        {
            "stand 4 4-10", "walk 3 3-8", "sit 2 10-30", "stretch 1 4-4 while sit", "hum_sit 1 2000 x 2-4", "hum_stand 1 2000 x 2-4", "nod 1 2-2",
        }, all.Where(b => b.Idle).Select(b => $"{(b.Steps[0].Walk ? "walk" : b.Steps[0].Motion)} {b.Start.Weight} "
            + (b.Steps[0].Times is { } n ? $"{b.Steps[0].Ms} x {n[0]}-{n[1]}" : $"{b.Steps[0].Sec![0]}-{b.Steps[0].Sec![1]}")
            + (b.When is null ? string.Empty : " while " + b.When.Pose)));
        Assert.DoesNotContain(all.SelectMany(b => b.Steps), s => s.Motion == "sleep");

        DesktopBehavior highfive = all.Single(b => b.Start.EverySec is not null);
        Assert.Equal(("highfive", "partner"), (highfive.Id, highfive.With));
        Assert.Equal(new[] { 60, 180 }, highfive.Start.EverySec);
        Assert.Equal(new BehaviorStep[] { new(Approach: 0.55), new("highfive", 1600) }, highfive.Steps);

        Assert.Equal(new[] { "clap_stand_init 500, clap_stand 2400 (stand)", "clap_sit_init 500, clap_sit 2400 (sit)" }, all.Where(b => b.Start.On == "finished").Select(Line));
        Assert.All(all.Where(b => b.Start.On == "finished"), b => Assert.Null(b.Start.Within));

        DesktopBehavior[] chatter = all.Where(b => b.Start.On == "chatter").ToArray();
        Assert.Equal(new[] { "chat", "praise", "prank" }, chatter.Select(b => b.Start.Of));
        Assert.Equal(new[] { "approach 0.65, face, talk 4000", "approach 0.65, face, greet 6000", "approach 0.65, face, laugh 6000" }, chatter.Select(Line));
        Assert.All(chatter, b => Assert.Equal((220.0, "partner"), (b.Start.Within, b.With)));

        DesktopBehavior worker = all.Single(b => b.Start.On == "working");
        Assert.Equal("approach 0.7 spacing 0.6, cheer 1800 (stand)", Line(worker));
        Assert.Equal((220.0, 120), (worker.Start.Within, worker.Start.CooldownSec));

        DesktopBehavior[] singing = all.Where(b => b.Start.On == "motion").ToArray();
        Assert.All(singing, b => Assert.Equal(("sing", 1200.0), (b.Start.Of, b.Start.Within)));
        Assert.Equal(new[] { 2, 2, 1, 1, 1, 1 }, singing.Select(b => b.Start.Weight));

        // Half a minute to a minute of each.
        Assert.Equal(new[]
        {
            "approach 0.9 spacing 0.6, clap_stand_init 500, clap_stand 1200 while x 25-50",
            "approach 0.9 spacing 0.6, clap_sit_init 500, clap_sit 1200 while x 25-50",
            "approach 0.9 spacing 0.6, cheer 1800 while x 17-33", "approach 0.9 spacing 0.6, hum_stand 2000 while x 15-30",
            "approach 0.9 spacing 0.6, hum_sit 2000 while x 15-30", "approach 0.9 spacing 0.6, sit 3000 while x 10-20",
        }, singing.Select(Line));
    }

    private static string Line(DesktopBehavior b) => string.Join(", ", b.Steps.Select(s =>
        s.Face ? "face"
        : s.Approach is not null ? FormattableString.Invariant($"approach {s.Approach}") + (s.Spacing is null ? string.Empty : FormattableString.Invariant($" spacing {s.Spacing}"))
        : s.Motion + " " + s.Ms + (s.While ? " while" : string.Empty) + (s.Times is { } n ? $" x {n[0]}-{n[1]}" : string.Empty))) + (b.When is null ? string.Empty : $" ({b.When.Pose})");

    [Theory]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "motion": "a_new_motion", "ms": 5 } ] }""", null)]
    [InlineData("""{ "id": "a", "start": { "on": "finished", "within": 90 }, "steps": [ { "approach": 0.4 }, { "motion": "nod", "ms": 5 } ] }""", null)]
    [InlineData("""{ "id": "stand", "start": { "weight": 1 }, "steps": [ { "motion": "nod", "ms": 5 } ] }""", "/behaviors/20/id")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "motion": "nod", "sec": [ 5, 4 ] } ] }""", "/behaviors/20/steps/0/sec")]
    [InlineData("""{ "id": "a", "start": { "every_sec": [ 5, 4 ] }, "with": "partner", "steps": [ { "face": true } ] }""", "/behaviors/20/start/every_sec")]
    [InlineData("""{ "id": "a", "start": { "every_sec": [ 4, 5 ] }, "steps": [ { "face": true } ] }""", "/behaviors/20/with")]
    [InlineData("""{ "id": "a", "start": { "on": "working" }, "with": "partner", "steps": [ { "face": true } ] }""", "/behaviors/20/with")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "when": { "pose": "flying" }, "steps": [ { "motion": "nod", "ms": 5 } ] }""", "/behaviors/20/when/pose")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "face": true } ] }""", "/behaviors/20/steps/0")]
    [InlineData("""{ "id": "a", "start": { "on": "working" }, "steps": [ { "face": true }, { "approach": 1 } ] }""", "/behaviors/20/steps/1")]
    [InlineData("""{ "id": "a", "start": { "on": "working" }, "steps": [ { "motion": "nod", "ms": 5, "while": true }, { "motion": "stand", "ms": 5 } ] }""", null)]
    [InlineData("""{ "id": "a", "start": { "on": "finished" }, "steps": [ { "motion": "nod", "ms": 5, "while": true } ] }""", "/behaviors/20/steps/0")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "motion": "nod", "ms": 5, "times": [ 2, 3 ] } ] }""", null)]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "motion": "nod", "ms": 5, "times": [ 3, 2 ] } ] }""", "/behaviors/20/steps/0/times")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "motion": "nod", "sec": [ 4, 5 ], "times": [ 2, 3 ] } ] }""", "")]
    [InlineData("""{ "id": "a", "start": { "on": "dancing" }, "steps": [ { "face": true } ] }""", "")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [ { "jump": 1 } ] }""", "")]
    [InlineData("""{ "id": "a", "start": { "weight": 1 }, "steps": [] }""", "")]
    public void A_behaviour_is_added_by_data_and_a_wrong_one_falls_back_to_the_defaults_TA23_2(string added, string? path)
    {
        using var temp = new TempDirectory();
        JsonNode node = DataFiles.ReadDefaultNode(DataFiles.Behaviors);
        node["behaviors"]!.AsArray().Add(JsonNode.Parse(added));
        File.WriteAllText(Path.Combine(temp.Path, DataFiles.Behaviors), node.ToJsonString());
        var (data, issues) = GameDataLoader.Load(temp.Path);

        Assert.Equal(path is null ? 21 : 20, data.Behaviors.Behaviors.Count);
        if (path is null)
        {
            Assert.Empty(issues);
            return;
        }

        // The place a schema failure is reported at belongs to the schema library.
        DataIssue issue = Assert.Single(issues);
        Assert.Equal(DataFiles.Behaviors, issue.FileName);
        Assert.StartsWith(path, issue.FirstErrorPath, StringComparison.Ordinal);
    }

    [Fact]
    public void Resting_needs_something_to_do_in_every_posture_TA23_2()
    {
        GameData data = GameDataLoader.Load(string.Empty).Data;
        BehaviorsConfig cut = data.Behaviors with { Behaviors = data.Behaviors.Behaviors.Where(b => !b.Idle || b.When is not null).ToList() };

        Assert.Equal(new DataIssue(DataFiles.Behaviors, "/behaviors", null), Assert.Single(CrossValidator.Validate(data with { Behaviors = cut })));
    }

    [Fact]
    public void Landing_sobbing_and_sulking_defaults_TA23_2()
    {
        using var temp = new TempDirectory();
        DesktopConfig cfg = GameDataLoader.Load(temp.Path).Data.Desktop;

        Assert.Equal("fall", cfg.Motions["falling"]);
        Assert.Equal(new DesktopTimedMotion[] { new("splat", 1600), new("splat_to_stand", 1000, "splat") }, cfg.Splat);
        Assert.Equal(3, cfg.Sob.After);
        Assert.DoesNotContain("landed", cfg.Motions.Keys);
        Assert.Equal(new DesktopTimedMotion[] { new("splat", 1600), new("splat_to_sob", 900, "splat"), new("sob", 5400), new("sob_to_stand", 700) }, cfg.Sob.Motions);
        Assert.Equal(new DesktopSulk(300, "sulk", "sulk", 3000), cfg.Sulk);
        Assert.Equal(new DesktopTimedMotion[] { new("complete", 1800), new("complete_v", 1800), new("cheer", 1800), new("happy", 1800) }, cfg.Completes);
        Assert.Equal(new DesktopTimedMotion[] { new("cheer_jump", 2400) }, cfg.CompleteVariants["cheer"]);
        Assert.Equal(new DesktopTimedMotion[] { new("angry_mid", 2400), new("angry_big", 2400), new("annoyed", 2240) }, cfg.Anger.Motions);
        Assert.Equal(new DesktopTimedMotion[] { new("hum_sit", 2000), new("nod", 3000) }, cfg.Thanks);
        Assert.Equal((1750, 16, 12), (cfg.PetMs, cfg.EffectFps["pet"], cfg.EffectFps["bonk"]));
    }

    [Fact]
    public void Motion_effects_defaults_TA23_2()
    {
        using var temp = new TempDirectory();
        DesktopConfig cfg = GameDataLoader.Load(temp.Path).Data.Desktop;

        Assert.Equal(33, cfg.EffectFps["glowstick"]);
        Assert.Equal(new[] { "cheer", "cheer_jump", "clap_sit", "clap_stand" }, Motions(cfg, "glowstick"));
        Assert.Equal(new[] { "sing" }, Motions(cfg, "notes_pop"));
        Assert.Equal(new[] { "hum_sit", "hum_stand" }, Motions(cfg, "notes_float"));
        Assert.Equal(7, cfg.MotionEffects.Count);
    }

    private static string[] Motions(DesktopConfig cfg, string effect) =>
        cfg.MotionEffects.Where(m => m.Value == effect).Select(m => m.Key).OrderBy(k => k, System.StringComparer.Ordinal).ToArray();
}
