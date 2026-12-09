using System;
using System.Collections.Generic;
using AgentView.Core.Text;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class CodePointComparerTests
{
    [Fact]
    public void PrivateUseVersusSupplementary_FollowsCodePointOrder()
    {
        const string PrivateUse = "\ue000";
        const string Emoji = "\U0001F600";

        // UTF-16 ordinal order puts the surrogate pair (0xD83D...) first; code point order must not.
        Assert.True(string.CompareOrdinal(PrivateUse, Emoji) > 0);
        Assert.True(CodePointComparer.Instance.Compare(PrivateUse, Emoji) < 0);
    }

    [Fact]
    public void SortsKoreanNamesByCodePoint()
    {
        var names = new List<string> { "카이토", "루카", "미쿠", "렌", "린" };
        names.Sort(CodePointComparer.Instance);
        Assert.Equal(new[] { "렌", "루카", "린", "미쿠", "카이토" }, names);
    }

    [Fact]
    public void PrefixAndNullOrdering()
    {
        Assert.True(CodePointComparer.Instance.Compare("ab", "abc") < 0);
        Assert.True(CodePointComparer.Instance.Compare("abc", "ab") > 0);
        Assert.Equal(0, CodePointComparer.Instance.Compare("same", "same"));
        Assert.True(CodePointComparer.Instance.Compare(null, "a") < 0);
        Assert.True(CodePointComparer.Instance.Compare("a", null) > 0);
    }

    [Fact]
    public void CountCodePoints_CountsRunes()
    {
        Assert.Equal(2, CodePointComparer.CountCodePoints("\U0001F600a"));
        Assert.Equal(0, CodePointComparer.CountCodePoints(string.Empty));
        Assert.Throws<ArgumentNullException>(() => CodePointComparer.CountCodePoints(null!));
    }
}
