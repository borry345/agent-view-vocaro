using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>R41: session label from title or folder, first 8 chars of the sid as fallback; idle cards show the display name.</summary>
public sealed class LabelResolverTests
{
    private const string Sid = "0123456789-abcdef";

    [Fact]
    public void Title_source_uses_session_title() =>
        Assert.Equal("Fix bug", LabelResolver.Label(CardKind.Session, Sid, "Fix bug", "proj", null, LabelSource.Title));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_title_falls_back_to_first_eight_of_sid(string? title) =>
        Assert.Equal("01234567", LabelResolver.Label(CardKind.Session, Sid, title, "proj", null, LabelSource.Title));

    [Fact]
    public void Folder_source_uses_folder_label_then_sid_prefix()
    {
        Assert.Equal("proj", LabelResolver.Label(CardKind.Session, Sid, "Fix", "proj", null, LabelSource.Folder));
        Assert.Equal("01234567", LabelResolver.Label(CardKind.Session, Sid, "Fix", null, null, LabelSource.Folder));
    }

    [Fact]
    public void Short_sid_is_used_whole() =>
        Assert.Equal("abc", LabelResolver.Label(CardKind.Session, "abc", null, null, null, LabelSource.Title));

    [Fact]
    public void Idle_card_shows_the_display_name_whatever_the_source() =>
        Assert.Equal("미쿠", LabelResolver.Label(CardKind.Idle, null, "t", "f", "미쿠", LabelSource.Folder));
}
