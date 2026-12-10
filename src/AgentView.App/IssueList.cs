using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AgentView.Core.Issues;
using AgentView.Core.Logging;

namespace AgentView.App;

/// <summary>One button of an issue row.</summary>
internal sealed record IssueButton(IssueAction Action, string Label);

/// <summary>One line of the info tab's app issue list.</summary>
internal sealed record IssueRow(string Id, string Kind, string Time, string Summary, bool Resolved, IReadOnlyList<IssueButton> Actions);

/// <summary>F13 app issue list: the texts of the ledger entries and the one file operation an action needs.</summary>
internal static class IssueList
{
    /// <summary>Summary key: a user data file was not applied.</summary>
    public const string DataFileKey = "ui.issue.data_file";

    /// <summary>Summary key: a user data file conflicts with another.</summary>
    public const string DataFilePeerKey = "ui.issue.data_file_peer";

    /// <summary>Summary key: the save came back from the backup.</summary>
    public const string SaveRestoredKey = "ui.issue.save_restored";

    /// <summary>Summary key: save and backup were unreadable.</summary>
    public const string SaveFreshKey = "ui.issue.save_fresh";

    /// <summary>Summary key: writing the save fails.</summary>
    public const string SaveWriteKey = "ui.issue.save_write";

    private const string LogCategory = "Issues";

    /// <summary>Rows in ledger order (newest first). Resolved rows have no buttons.</summary>
    public static IReadOnlyList<IssueRow> Rows(IReadOnlyList<AppIssue> items, UiText text, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(zone);
        return items.Select(i => new IssueRow(
            i.Id,
            text.Get("ui.issue.kind." + Snake(i.Kind.ToString())),
            TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(i.RaisedAtMs), zone).ToString("HH:mm", CultureInfo.InvariantCulture),
            text.Format(i.SummaryKey, i.SummaryArgs.Select(a => (a.Key, a.Value)).ToArray()),
            i.Resolved,
            i.Resolved
                ? Array.Empty<IssueButton>()
                : i.Actions.Select(a => new IssueButton(a, text.Get("ui.issue.action." + Snake(a.ToString())))).ToArray())).ToList();
    }

    /// <summary>Text of the tray entry that opens the list, or null when there is nothing unresolved.</summary>
    public static string? TrayLabel(int unresolved, UiText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return unresolved > 0 ? text.Format(UiKeys.TrayIssues, ("count", unresolved.ToString(CultureInfo.InvariantCulture))) : null;
    }

    /// <summary>Renames dir/name to name.disabled-yyyyMMdd-HHmmss.ext so only the built-in file is used. False when it did not happen.</summary>
    public static bool DisableUserFile(string dir, string name, DateTime now)
    {
        string from = Path.Combine(dir, name);
        if (!File.Exists(from))
        {
            return false;
        }

        string to = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + ".disabled-"
            + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + Path.GetExtension(name));
        try
        {
            File.Move(from, to);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Disabling " + name + " failed: " + ex.GetType().Name + ".");
            return false;
        }
    }

    private static string Snake(string name) =>
        string.Concat(name.Select((c, i) => char.IsUpper(c) ? (i > 0 ? "_" : string.Empty) + char.ToLowerInvariant(c) : c.ToString()));
}
