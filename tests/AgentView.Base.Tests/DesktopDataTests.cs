using System.IO;
using System.Linq;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>TA23-2: desktop.json is loaded with the other data files.</summary>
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
        Assert.Equal(new[] { "stand", "walk", "sit", "sleep", "stretch", "hum_sit", "hum_stand", "nod" }, data.Desktop.Rest.Select(r => r.Action));
        Assert.Contains(DataFiles.Desktop, DataFiles.All);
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
