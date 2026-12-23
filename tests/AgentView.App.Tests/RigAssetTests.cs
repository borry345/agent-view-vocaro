using System.IO;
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
            "clap_stand_init", "clap_stand", "clap_sit_init", "clap_sit", "angry_mid", "angry_big", "annoyed" })
        {
            Assert.True(c.Animations.ContainsKey(m), m);
        }
    }
}
