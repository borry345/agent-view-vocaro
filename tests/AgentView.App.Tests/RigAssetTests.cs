using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Types;
using ChibiRig;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA23-1: the shipped rigs load with the referenced chibi-rig and have every motion the desktop mode names.</summary>
public sealed class RigAssetTests
{
    [Theory]
    [InlineData("hatsune_miku")]
    [InlineData("kasane_teto")]
    [InlineData("adachi_rei")]
    public void Shipped_rig_loads_with_every_desktop_motion_TA23_1(string id)
    {
        ChibiCharacter c = CharacterIO.Load(Path.Combine(Fx.RepoRoot(), "assets", "characters", id, "default", "rig"));

        Assert.Equal("root", c.Bones[0].Name);
        foreach (string m in new[] { "stand", "walk", "sit", "sleep", "work_floor", "wave", "question", "alert", "complete", "carried", "react", "pet", "bonk", "talk", "greet", "laugh",
            "stand_to_sit", "sit_to_stand", "stand_to_sleep", "sleep_to_stand", "stand_to_floor", "floor_to_stand", "stretch", "hum_sit", "hum_stand", "nod",
            "complete_v", "cheer", "happy", "eat", "eat_end", "eat_yummy", "eat_yummy_nod", "eat_yummy_cheek", "eat_yummy_jump",
            "clap_stand_init", "clap_stand", "clap_sit_init", "clap_sit", "angry_mid", "angry_big", "annoyed",
            "fall", "splat", "splat_to_stand", "splat_to_sob", "sob", "sob_to_stand", "sulk", "cheer_jump" })
        {
            Assert.True(c.Animations.ContainsKey(m), m);
        }

        foreach (DesktopBehavior b in Fx.Defaults.Behaviors.Behaviors)
        {
            foreach (string m in b.Steps.Select(s => s.Motion).Append(b.Start.On == "motion" ? b.Start.Of : null).OfType<string>())
            {
                Assert.True(c.Animations.ContainsKey(m), b.Id + ": " + m);
            }

            // A repeated motion is repeated as a whole.
            Assert.All(b.Steps.Where(s => s.While || s.Times is not null), s => Assert.Equal(s.Ms!.Value, (int)Math.Round(c.Animations[s.Motion!].Duration * 1000)));
        }

        Assert.Contains(Fx.Defaults.Desktop.Sulk.Face, c.Swaps["face"].Keys);
    }

    [Theory]
    [InlineData("hatsune_miku")]
    [InlineData("kasane_teto")]
    [InlineData("adachi_rei")]
    public void Timed_motions_are_not_cut_short_or_in_the_middle_of_a_loop_TA23_1(string id)
    {
        ChibiCharacter c = CharacterIO.Load(Path.Combine(Fx.RepoRoot(), "assets", "characters", id, "default", "rig"));
        DesktopConfig cfg = Fx.Defaults.Desktop;
        IEnumerable<DesktopTimedMotion> timed = cfg.EatAfter.Concat(cfg.Splat).Concat(cfg.Sob.Motions).Concat(cfg.Completes)
            .Concat(cfg.CompleteVariants.Values.SelectMany(v => v)).Concat(cfg.Anger.Motions).Concat(cfg.Thanks)
            .Append(new(cfg.Sulk.Motion, cfg.Sulk.Ms)).Append(new(cfg.Motions["pet"], cfg.PetMs)).Append(new(cfg.Motions["bonk"], cfg.BonkMs))
            .Append(new(cfg.Motions["snack"], cfg.EatMs));
        foreach (DesktopTimedMotion m in timed)
        {
            ChibiAnimation a = c.Animations[m.Motion];
            int length = (int)Math.Round(a.Duration * 1000);
            Assert.True(a.Loop ? m.Ms % length == 0 : m.Ms >= length, $"{m.Motion}: {m.Ms} ms, the rig motion is {length} ms");
        }
    }
}
