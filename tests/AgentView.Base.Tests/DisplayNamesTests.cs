using System;
using AgentView.Core.Names;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class DisplayNamesTests
{
    private const int MaxLen = 12;

    [Theory]
    [InlineData("미쿠", "미쿠")]
    [InlineData("  린  ", "린")]
    [InlineData("하츠네 미쿠", "하츠네 미쿠")]
    [InlineData("abcdefghijkl", "abcdefghijkl")]
    public void Valid_ReturnsTrimmedName(string raw, string expected)
    {
        (string? name, string? error) = DisplayNames.Validate(raw, MaxLen);
        Assert.Null(error);
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\u3000")]
    public void EmptyOrWhitespace_Rejected(string raw)
    {
        Assert.Equal((null, DisplayNames.ErrorEmpty), DisplayNames.Validate(raw, MaxLen));
    }

    [Fact]
    public void ThirteenCodePoints_Rejected()
    {
        Assert.Equal((null, DisplayNames.ErrorTooLong), DisplayNames.Validate("abcdefghijklm", MaxLen));
    }

    [Fact]
    public void Length_CountsCodePointsNotUtf16Units()
    {
        string twelveEmoji = string.Concat(System.Linq.Enumerable.Repeat("\U0001F600", 12));
        Assert.Equal(24, twelveEmoji.Length);
        Assert.Equal((twelveEmoji, (string?)null), DisplayNames.Validate(twelveEmoji, MaxLen));
        Assert.Equal((null, DisplayNames.ErrorTooLong), DisplayNames.Validate(twelveEmoji + "\U0001F600", MaxLen));
    }

    [Fact]
    public void Nfc_IsAppliedBeforeCounting()
    {
        string decomposed = new string('e', 11) + "e\u0301";
        (string? name, string? error) = DisplayNames.Validate(decomposed, MaxLen);
        Assert.Null(error);
        Assert.Equal(new string('e', 11) + "\u00e9", name);
    }

    [Theory]
    [InlineData("a\nb")]
    [InlineData("abc\n")]
    [InlineData("a\tb")]
    [InlineData("a\u0007")]
    public void ControlCharacters_Rejected(string raw)
    {
        Assert.Equal((null, DisplayNames.ErrorControl), DisplayNames.Validate(raw, MaxLen));
    }

    [Fact]
    public void UnpairedSurrogate_Rejected()
    {
        Assert.Equal((null, DisplayNames.ErrorInvalid), DisplayNames.Validate("a\ud800b", MaxLen));
    }

    [Fact]
    public void DuplicateNamesAreNotTheValidatorsConcern()
    {
        Assert.Equal(DisplayNames.Validate("미쿠", MaxLen), DisplayNames.Validate("미쿠", MaxLen));
    }

    [Fact]
    public void MaxLenBelowOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayNames.Validate("a", 0));
    }
}
