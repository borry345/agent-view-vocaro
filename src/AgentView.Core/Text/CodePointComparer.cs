using System.Collections.Generic;
using System.Text;
using System;

namespace AgentView.Core.Text;

/// <summary>Compares strings by Unicode code point (Rune.Value) order and counts code points (R7, R17).</summary>
public sealed class CodePointComparer : IComparer<string>
{
    /// <summary>Shared instance.</summary>
    public static readonly CodePointComparer Instance = new();

    private CodePointComparer()
    {
    }

    /// <summary>Code point order; null sorts first; a prefix sorts before the longer string.</summary>
    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        StringRuneEnumerator left = x.EnumerateRunes();
        StringRuneEnumerator right = y.EnumerateRunes();
        while (true)
        {
            bool hasLeft = left.MoveNext();
            bool hasRight = right.MoveNext();
            if (!hasLeft || !hasRight)
            {
                return hasLeft == hasRight ? 0 : (hasLeft ? 1 : -1);
            }

            int diff = left.Current.Value.CompareTo(right.Current.Value);
            if (diff != 0)
            {
                return diff;
            }
        }
    }

    /// <summary>Number of code points (Runes) in s, not UTF-16 units.</summary>
    public static int CountCodePoints(string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        int count = 0;
        foreach (Rune rune in s.EnumerateRunes())
        {
            count++;
        }

        return count;
    }
}
