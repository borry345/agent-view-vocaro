using System.IO;
using ChibiRig;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA23-1: the shipped rigs load with the referenced chibi-rig and have every motion the desktop mode names.</summary>
public sealed class RigAssetTests
{
    [Theory]
    [InlineData("miku")]
    [InlineData("teto")]
    [InlineData("adachi_rei")]
    public void Shipped_rig_loads_with_every_desktop_motion_TA23_1(string id)
    {
        ChibiCharacter c = CharacterIO.Load(Path.Combine(Fx.RepoRoot(), "assets", "characters", id, "default", "rig"));

        Assert.Equal("root", c.Bones[0].Name);
        foreach (string m in new[] { "stand", "walk", "sit", "sleep", "floor_work", "wave", "question", "alert", "complete", "carried", "react", "pet", "bonk", "talk", "greet", "laugh" })
        {
            Assert.True(c.Animations.ContainsKey(m), m);
        }
    }
}
