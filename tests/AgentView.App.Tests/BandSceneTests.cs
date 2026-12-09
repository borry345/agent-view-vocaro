using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>Scene building, click decisions (TA13-5), overlays, animation gate (TA17-3) and HUD day (TA19 display).</summary>
public sealed class BandSceneTests
{
    // Default strings plus the UI keys requested from the data owner (values are test stand-ins, not the proposed wording).
    private static readonly UiText Text = new(Defaults.Strings with
    {
        Strings = new Dictionary<string, string>(Defaults.Strings.Strings)
        {
            [UiKeys.OverlayFormat] = "{folder} | {state}",
            [UiKeys.OverlayNullFormat] = "{name} {line}",
            [UiKeys.HudGameDay] = "day {day}",
        },
    });

    private static BandScene Build(BandModel model, bool overlay = true) =>
        BandScene.Build(model, Defaults, Text, overlay, null, null);

    private static BandModel NullAndMiku() =>
        Model(new[] { R("miku", 1) }, new[] { S("s1", UnitState.Working, @"C:\src\alpha"), S("n1", UnitState.Permission, @"D:\repo\beta") },
              new[] { A("s1", "miku"), A("n1", null, 5) });

    [Fact]
    public void TA13_5_NullBody_LeftClickSendsNoCommand_RightClickOpensNoMenu()
    {
        BandScene scene = Build(NullAndMiku());
        SceneBody nul = scene.Bodies.Single(b => b.IsNull);
        SceneBody miku = scene.Bodies.Single(b => !b.IsNull);

        Assert.Null(BandScene.LeftClickCommand(nul));
        Assert.False(BandScene.OpensMenu(nul));
        Assert.Equal(new Command(CommandKinds.Talk, "miku"), BandScene.LeftClickCommand(miku));
        Assert.True(BandScene.OpensMenu(miku));
        Assert.Null(BandScene.LeftClickCommand(null));
    }

    [Fact]
    public void TA13_5_HitTestFindsTheNullBodyWhereItIsDrawn()
    {
        BandScene scene = Build(NullAndMiku());
        SceneBody nul = scene.Bodies.Single(b => b.IsNull);

        SceneBody? hit = scene.HitTest(nul.X + 16, nul.Y + 16);

        Assert.Same(nul, hit);
        Assert.Null(scene.HitTest(nul.X + 16, 2));
    }

    [Fact]
    public void Overlay_ShowsFolderAndStateName_NullKeepsItsNameWhenOff()
    {
        BandScene on = Build(NullAndMiku());
        BandScene off = Build(NullAndMiku(), overlay: false);
        string nullName = Defaults.Strings.Strings["null.name"];

        SceneBody mikuOn = on.Bodies.Single(b => b.Placement.CharId == "miku");
        Assert.Contains("alpha", mikuOn.Overlay);
        Assert.Contains(Defaults.Strings.Strings["state.working"], mikuOn.Overlay);
        Assert.DoesNotContain(@"C:\", mikuOn.Overlay);
        Assert.Contains(nullName, on.Bodies.Single(b => b.IsNull).Overlay);
        Assert.Contains("beta", on.Bodies.Single(b => b.IsNull).Overlay);

        Assert.Null(off.Bodies.Single(b => b.Placement.CharId == "miku").Overlay);
        Assert.Equal(nullName, off.Bodies.Single(b => b.IsNull).Overlay);
    }

    [Fact]
    public void Bubbles_FollowTheR20TableInTheScene()
    {
        BandScene scene = Build(NullAndMiku());

        Assert.Null(scene.Bodies.Single(b => !b.IsNull).Bubble);
        Assert.Equal("!", scene.Bodies.Single(b => b.IsNull).Bubble);
    }

    [Fact]
    public void OffDutyOverlay_OneRecentlyClosedEntry_LabelsTheRestingBody()
    {
        BandModel closed = Model(new[] { R("miku", 1), R("rin", 2) },
                                 recentlyClosed: new[] { new ClosedSessionView("s1", "miku", @"C:\src\alpha", 1_000) });

        BandScene scene = Build(closed);

        string? label = Assert.Single(scene.Bodies, b => b.Overlay is not null).Overlay;
        Assert.Equal("miku", scene.Bodies.Single(b => b.Overlay is not null).Placement.CharId);
        Assert.Contains("alpha", label);
        Assert.Contains(Defaults.Strings.Strings["state.off_duty"], label);
        Assert.DoesNotContain(@"C:\", label);
    }

    [Fact]
    public void OffDutyOverlay_EmptyList_NoLabel_AndOverlayOffHidesIt()
    {
        var entry = new[] { new ClosedSessionView("s1", "miku", @"C:\src\alpha", 1_000) };

        Assert.All(Build(Model(new[] { R("miku", 1) })).Bodies, b => Assert.Null(b.Overlay));
        Assert.All(Build(Model(new[] { R("miku", 1) }, recentlyClosed: entry), overlay: false).Bodies, b => Assert.Null(b.Overlay));
    }

    [Fact]
    public void TA17_3_PlaceholderSprites_KeepTheAnimationTimerStopped()
    {
        using var temp = new TempDirectory();
        var sprites = new SpriteSheets(temp.Path, Defaults);
        BandScene scene = Build(Model(new[] { R("miku", 1), R("rin", 2), R("len", 3) }));
        var art = new ArtImage(scene.ArtWidth, BandMetrics.ArtHeight);

        IReadOnlyList<int> frames = BandRenderer.Render(art, scene, sprites, Defaults.Poses, 0, Defaults.Ui.AnimationFps);

        Assert.Equal(3, frames.Count);
        Assert.False(AnimationGate.ShouldRun(frames));
        Assert.Contains(art.Pixels, p => p != 0);
    }

    [Fact]
    public void TA17_3_AnyMultiFramePose_StartsTheTimer()
    {
        Assert.True(AnimationGate.ShouldRun(new[] { 1, 4, 1 }));
        Assert.False(AnimationGate.ShouldRun(new int[0]));
    }

    [Fact]
    public void Render_LeavesTheBubbleStripTransparentForClickThrough()
    {
        using var temp = new TempDirectory();
        BandScene scene = Build(Model(new[] { R("miku", 1) }));
        var art = new ArtImage(scene.ArtWidth, BandMetrics.ArtHeight);

        BandRenderer.Render(art, scene, new SpriteSheets(temp.Path, Defaults), Defaults.Poses, 0, 4);

        Assert.Equal(0u, art.Get(1, 1));
        Assert.Equal(0xFFu, art.Get(1, BandMetrics.BubbleStrip + 1) >> 24);
    }

    [Fact]
    public void TA19_HudShowsTheSnapshotGameDay()
    {
        string day = BandScene.GameDayText(Text, Model(new[] { R("miku", 1) }, gameDay: 7));

        Assert.Contains("7", day);
        Assert.DoesNotContain("{day}", day);
    }

    [Fact]
    public void Scene_OverflowAndSignatureAreStable()
    {
        BandModel model = Model(new[] { R("miku", 1), R("rin", 2), R("len", 3), R("luka", 4), R("kaito", 5) });

        BandScene a = Build(model);
        BandScene b = Build(model);

        Assert.Equal(1, a.Overflow);
        Assert.Equal(4, a.Bodies.Count);
        Assert.Equal(a.Signature, b.Signature);
    }
}
