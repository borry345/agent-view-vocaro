using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>Sprite loader: poses.json fallback chain, placeholder generation and sheet.json parsing (no windows).</summary>
public sealed class SpriteSheetsTests
{
    private static readonly PosesConfig Poses = Fx.Defaults.Poses;

    private static IReadOnlyDictionary<string, PoseInfo> Keys(params string[] keys) =>
        keys.Select((k, i) => (k, i)).ToDictionary(p => p.k, p => new PoseInfo(p.i, 1, 1, true));

    [Theory]
    [InlineData("hum", "wait")]
    [InlineData("floor_sit", "wait")]
    [InlineData("sit", "wait")]
    [InlineData("cheer", "react")]
    [InlineData("talk", "react")]
    [InlineData("sleep", "rest")]
    [InlineData("walk", "rest")]
    [InlineData("work", "work")]
    public void FallbackChain_LandsOnARequiredPose(string key, string expected)
    {
        Assert.Equal(expected, SpriteSheets.ResolvePose(key, Keys("work", "wait", "rest", "react"), Poses));
    }

    [Fact]
    public void FallbackChain_StopsAtTheFirstPoseTheSheetHas()
    {
        Assert.Equal("sit", SpriteSheets.ResolvePose("hum", Keys("work", "wait", "rest", "react", "sit"), Poses));
    }

    [Fact]
    public void UnknownKey_UsesTheFirstRequiredPose()
    {
        Assert.Equal("work", SpriteSheets.ResolvePose("dance", Keys("rest", "work", "wait", "react"), Poses));
    }

    [Fact]
    public void FallbackCycle_DoesNotLoop()
    {
        PosesConfig cyclic = Poses with { Fallback = new Dictionary<string, string> { ["a"] = "b", ["b"] = "a" } };

        Assert.Equal("work", SpriteSheets.ResolvePose("a", Keys("work"), cyclic));
    }

    [Fact]
    public void Placeholder_HasEveryRequiredPoseWithOneFrame()
    {
        SpriteSheet sheet = SpriteSheets.MakePlaceholder("hatsune_miku/default", "hatsune_miku", Poses, false);

        Assert.True(sheet.IsPlaceholder);
        Assert.Equal(Poses.Required.OrderBy(k => k), sheet.Poses.Keys.OrderBy(k => k));
        Assert.All(sheet.Poses.Values, p => Assert.Equal(1, p.Frames));
        Assert.Equal(32, sheet.FrameWidth);
        Assert.Equal(32 * Poses.Required.Count, sheet.Image.Height);
        Assert.Contains(sheet.Image.Pixels, px => px >> 24 == 0xFF);
    }

    [Fact]
    public void Placeholder_ColoursDifferPerCharacterAndAreStable()
    {
        Assert.Equal(SpriteSheets.ColorFor("hatsune_miku"), SpriteSheets.ColorFor("hatsune_miku"));
        Assert.NotEqual(SpriteSheets.ColorFor("hatsune_miku"), SpriteSheets.ColorFor("kagamine_rin"));
    }

    [Fact]
    public void NullPlaceholder_IsGreyWithTheSameKeys()
    {
        SpriteSheet nul = SpriteSheets.MakePlaceholder("_null/default", null, Poses, true);
        SpriteSheet miku = SpriteSheets.MakePlaceholder("hatsune_miku/default", "hatsune_miku", Poses, false);

        Assert.Equal(miku.Poses.Keys.OrderBy(k => k), nul.Poses.Keys.OrderBy(k => k));
        uint body = nul.Image.Get(16, 20);
        uint r = (body >> 16) & 0xFF, g = (body >> 8) & 0xFF, b = body & 0xFF;
        Assert.True(r == g && b >= r && b - r < 16, "null body should be grey, was " + body.ToString("X8"));
    }

    [Fact]
    public void MissingAssets_FallBackToPlaceholdersAndRecordThem()
    {
        using var temp = new TempDirectory();
        var sprites = new SpriteSheets(temp.Path, Fx.Defaults);

        SpriteSheet sheet = sprites.For("hatsune_miku", "default");
        ArtImage? desk = sprites.Furniture("desk_basic");

        Assert.True(sheet.IsPlaceholder);
        Assert.NotNull(desk);
        Assert.Equal(40, desk!.Width);
        Assert.Contains("hatsune_miku/default", sprites.PlaceholderKeys);
        Assert.Contains("furniture/desk_basic", sprites.PlaceholderKeys);
        Assert.Null(sprites.Furniture("no_such_furniture"));
    }

    [Fact]
    public void SheetJson_ParsesTheSpecLayout()
    {
        var parsed = SpriteSheets.ParseSheetJson("{\"frame_w\":32,\"frame_h\":32,\"poses\":{\"work\":{\"row\":0,\"frames\":4,\"fps\":4,\"loop\":true},\"react\":{\"row\":1,\"frames\":2,\"fps\":8,\"loop\":false}}}");

        Assert.NotNull(parsed);
        Assert.Equal(new PoseInfo(0, 4, 4, true), parsed!.Value.Poses["work"]);
        Assert.Equal(new PoseInfo(1, 2, 8, false), parsed.Value.Poses["react"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"frame_w\":32}")]
    [InlineData("{\"frame_w\":0,\"frame_h\":32,\"poses\":{\"work\":{\"row\":0,\"frames\":1}}}")]
    public void SheetJson_RejectsUnusableMetadata(string json)
    {
        Assert.Null(SpriteSheets.ParseSheetJson(json));
    }

    [Fact]
    public void MissingPng_ReadsAsNull()
    {
        using var temp = new TempDirectory();

        Assert.Null(SpriteSheets.TryReadPng(Path.Combine(temp.Path, "none.png")));
    }

    [Fact]
    public void FrameAt_AdvancesOnlyForMultiFramePoses()
    {
        var sheet = new SpriteSheet("x", new ArtImage(128, 64), 32, 32,
                                    new Dictionary<string, PoseInfo> { ["work"] = new(0, 4, 4, true), ["rest"] = new(1, 1, 1, true) }, false);

        Assert.Equal(new[] { 0, 1, 2, 3, 0 }, Enumerable.Range(0, 5).Select(t => sheet.FrameAt("work", t, 4)).ToArray());
        Assert.Equal(0, sheet.FrameAt("rest", 7, 4));
    }
}
