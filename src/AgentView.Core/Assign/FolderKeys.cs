using System;
using System.IO;

namespace AgentView.Core.Assign;

/// <summary>R8 folder keys: the normalized lower-case cwd used by folder regulars, and the display label.</summary>
public static class FolderKeys
{
    /// <summary>Returns the folder key of cwd: TrimEndingDirectorySeparator(GetFullPath(cwd)).ToLowerInvariant().
    /// A cwd that is not fully qualified is not expanded (GetFullPath would depend on the current directory);
    /// only separators are unified, the trailing separator is removed and the text is lower-cased (TECH F2). Empty input gives "".</summary>
    public static string CwdKey(string cwd)
    {
        ArgumentNullException.ThrowIfNull(cwd);
        if (cwd.Length == 0)
        {
            return string.Empty;
        }

        string normalized = Path.IsPathFullyQualified(cwd)
            ? Path.GetFullPath(cwd)
            : cwd.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        return Path.TrimEndingDirectorySeparator(normalized).ToLowerInvariant();
    }

    /// <summary>Returns the display label of cwd: the last element of the original (not normalized) path.</summary>
    public static string FolderLabel(string cwd)
    {
        ArgumentNullException.ThrowIfNull(cwd);
        return Path.GetFileName(Path.TrimEndingDirectorySeparator(cwd));
    }
}
