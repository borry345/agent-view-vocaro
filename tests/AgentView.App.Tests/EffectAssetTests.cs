using System.IO;
using AgentView.App.Desktop;
using AgentView.TestKit;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA23-9: effect pictures load from assets; missing files only mean no picture and no sound.</summary>
public sealed class EffectAssetTests
{
    private static string Assets => Path.Combine(Fx.RepoRoot(), "assets");

    [Fact]
    public void Shipped_effects_load() => DesktopBodyTests.Sta(() =>
    {
        ActorEffects fx = ActorEffects.Load(Assets);

        Assert.Equal((7, 14), (fx.Pat.Count, fx.Bonk.Count));
        Assert.Equal((30, 6), (fx.Glowstick.Count, fx.Notes.Count));
        Assert.NotNull(fx.Question);
        Assert.NotNull(fx.Bolt);
    });

    [Fact]
    public void Missing_files_are_silent_and_empty() => DesktopBodyTests.Sta(() =>
    {
        using var temp = new TempDirectory();
        ActorEffects fx = ActorEffects.Load(temp.Path);
        Assert.Equal((0, 0), (fx.Pat.Count, fx.Bonk.Count));
        Assert.Equal((0, 0), (fx.Glowstick.Count, fx.Notes.Count));
        Assert.Null(fx.Question);

        using var sounds = new Sounds(temp.Path, () => true);
        sounds.Pat();
        sounds.Bonk();
        sounds.Received();
        sounds.Sent();
        Assert.Equal(0, sounds.Played);
    });

    [Fact]
    public void Nothing_plays_while_sounds_are_off() => DesktopBodyTests.Sta(() =>
    {
        using var sounds = new Sounds(Assets, () => false);
        sounds.Pat();
        sounds.Bonk();
        Assert.Equal(0, sounds.Played);
    });
}
