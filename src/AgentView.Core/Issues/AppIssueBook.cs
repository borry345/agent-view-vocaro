using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Logging;

namespace AgentView.Core.Issues;

/// <summary>
/// R43: runtime ledger of app issues, not saved. The same kind, summary key and args while unresolved is one issue.
/// UI thread only. Every change writes one log line with kind, id and the file name args only.
/// </summary>
public sealed class AppIssueBook
{
    private const string LogCategory = "Issues";
    private readonly List<AppIssue> _items = new();
    private int _next;

    /// <summary>Issues, newest first. Resolved ones keep their place.</summary>
    public IReadOnlyList<AppIssue> Items => _items.OrderByDescending(i => i.RaisedAtMs).ThenByDescending(i => i.Id.Length).ThenByDescending(i => i.Id, StringComparer.Ordinal).ToList();

    /// <summary>Number of unresolved issues (the HUD warning count).</summary>
    public int UnresolvedCount => _items.Count(i => !i.Resolved);

    /// <summary>Goes up by one at every change; the UI redraws when it differs.</summary>
    public long Version { get; private set; }

    /// <summary>Records an issue, or returns the id of the same unresolved one.</summary>
    public string Raise(AppIssueKind kind, string summaryKey, IReadOnlyList<KeyValuePair<string, string>> args, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(summaryKey);
        ArgumentNullException.ThrowIfNull(args);
        AppIssue? same = _items.FirstOrDefault(i => !i.Resolved && i.Kind == kind && i.SummaryKey == summaryKey
                                                     && i.SummaryArgs.SequenceEqual(args));
        if (same is not null)
        {
            return same.Id;
        }

        string id = "issue-" + (++_next).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _items.Add(new AppIssue(id, kind, nowMs, summaryKey, args.ToList(), ActionsOf(kind, summaryKey), false, null));
        Version++;
        AppLog.Write(LogLevel.Warn, LogCategory, "Raised " + kind + " " + id + " " + string.Join(",", args.Select(a => a.Value)) + ".");
        return id;
    }

    /// <summary>Marks one issue resolved. False when it is unknown or already resolved.</summary>
    public bool Resolve(string id, long nowMs)
    {
        int index = _items.FindIndex(i => i.Id == id && !i.Resolved);
        if (index < 0)
        {
            return false;
        }

        _items[index] = _items[index] with { Resolved = true, ResolvedAtMs = nowMs };
        Version++;
        AppLog.Write(LogLevel.Info, LogCategory, "Resolved " + _items[index].Kind + " " + id + ".");
        return true;
    }

    /// <summary>Resolves every unresolved issue of a kind; returns how many.</summary>
    public int ResolveKind(AppIssueKind kind, long nowMs)
    {
        int count = 0;
        foreach (string id in _items.Where(i => !i.Resolved && i.Kind == kind).Select(i => i.Id).ToList())
        {
            count += Resolve(id, nowMs) ? 1 : 0;
        }

        return count;
    }

    private static IReadOnlyList<IssueAction> ActionsOf(AppIssueKind kind, string summaryKey) => kind switch
    {
        AppIssueKind.DataFile => new[] { IssueAction.OpenFolder, IssueAction.RestoreDefault },
        AppIssueKind.SaveLoad => new[] { IssueAction.OpenFolder },
        AppIssueKind.SaveWrite => new[] { IssueAction.Retry, IssueAction.OpenFolder },
        AppIssueKind.HookSilent => summaryKey.EndsWith("hook_silent_install", StringComparison.Ordinal)
            ? new[] { IssueAction.ReinstallHooks }
            : new[] { IssueAction.OpenSettings },
        _ => Array.Empty<IssueAction>(),
    };
}
