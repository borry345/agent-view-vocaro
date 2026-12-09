using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R41: the one line of text on a card. Resting card = display name; session card = title or folder, sid prefix as fallback.</summary>
public static class LabelResolver
{
    private const int SidPrefix = 8;

    /// <summary>Label of a card from the raw facts; null and blank sources fall back to the first 8 chars of the sid.</summary>
    public static string Label(CardKind kind, string? sid, string? sessionTitle, string? folderLabel, string? displayName, LabelSource source)
    {
        if (kind == CardKind.Idle)
        {
            return displayName ?? string.Empty;
        }

        string? chosen = source == LabelSource.Title ? sessionTitle : folderLabel;
        if (!string.IsNullOrWhiteSpace(chosen))
        {
            return chosen;
        }

        string s = sid ?? string.Empty;
        return s.Length <= SidPrefix ? s : s.Substring(0, SidPrefix);
    }
}
