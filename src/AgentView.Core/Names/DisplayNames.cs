using System.Globalization;
using System.Text;
using System;
using AgentView.Core.Text;

namespace AgentView.Core.Names;

/// <summary>R7 display name validation: NFC, trim, 1..maxLen code points, no control characters.</summary>
public static class DisplayNames
{
    /// <summary>Empty or whitespace-only name.</summary>
    public const string ErrorEmpty = "rename.error.empty";

    /// <summary>More code points than allowed.</summary>
    public const string ErrorTooLong = "rename.error.too_long";

    /// <summary>Contains a control character (including line breaks).</summary>
    public const string ErrorControl = "rename.error.control";

    /// <summary>Contains an unpaired surrogate.</summary>
    public const string ErrorInvalid = "rename.error.invalid";

    /// <summary>Returns (normalized name, null) when valid, or (null, strings error key).</summary>
    public static (string? Name, string? ErrorKey) Validate(string raw, int maxLen)
    {
        if (maxLen < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLen), "Maximum length must be at least 1.");
        }

        if (raw is null)
        {
            return (null, ErrorEmpty);
        }

        if (HasUnpairedSurrogate(raw))
        {
            return (null, ErrorInvalid);
        }

        string normalized = raw.Normalize(NormalizationForm.FormC);

        // Control characters are rejected before trimming so a trailing line break is not silently dropped.
        foreach (Rune rune in normalized.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Control)
            {
                return (null, ErrorControl);
            }
        }

        string trimmed = normalized.Trim();
        if (trimmed.Length == 0)
        {
            return (null, ErrorEmpty);
        }

        if (CodePointComparer.CountCodePoints(trimmed) > maxLen)
        {
            return (null, ErrorTooLong);
        }

        return (trimmed, null);
    }

    private static bool HasUnpairedSurrogate(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1]))
                {
                    return true;
                }

                i++;
            }
            else if (char.IsLowSurrogate(c))
            {
                return true;
            }
        }

        return false;
    }
}
