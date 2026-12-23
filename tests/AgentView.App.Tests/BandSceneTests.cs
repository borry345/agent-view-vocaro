using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>Dorm room picture used by the onboarding preview.</summary>
public sealed class BandSceneTests
{
    [Fact]
    public void Render_LeavesTheBubbleStripTransparentForClickThrough()
    {
        using var temp = new TempDirectory();
        BandScene scene = BandScene.Build(Model(new[] { R("hatsune_miku", 1) }), Defaults);
        var art = new ArtImage(scene.ArtWidth, BandMetrics.ArtHeight);

        BandRenderer.Render(art, scene, new SpriteSheets(temp.Path, Defaults), Defaults.Poses);

        Assert.Equal(0u, art.Get(1, 1));
        Assert.Equal(0xFFu, art.Get(1, BandMetrics.BubbleStrip + 1) >> 24);
    }

}
