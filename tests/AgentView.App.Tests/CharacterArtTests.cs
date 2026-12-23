using System.IO;
using AgentView.TestKit;
using Xunit;

namespace AgentView.App.Tests;

public sealed class CharacterArtTests
{
    [Fact]
    public void Only_characters_with_a_picture_or_rig_in_the_assets_folder_are_listed()
    {
        using var dir = new TempDirectory();
        Touch(dir.Path, "characters", "hatsune_miku", "default", "portrait.png");
        Touch(dir.Path, "characters", "kasane_teto", "default", "rig", "character.json");
        Directory.CreateDirectory(Path.Combine(dir.Path, "characters", "kagamine_len", "default"));

        Assert.Equal(new[] { "hatsune_miku", "kasane_teto" }, CharacterArt.Available(dir.Path, new[] { "hatsune_miku", "kagamine_len", "kasane_teto", "kagamine_rin" }));
    }

    [Fact]
    public void Without_any_art_there_is_no_restriction()
    {
        using var dir = new TempDirectory();

        Assert.Null(CharacterArt.Available(dir.Path, new[] { "hatsune_miku", "kagamine_len" }));
    }

    private static void Touch(params string[] parts)
    {
        string path = Path.Combine(parts);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }
}
