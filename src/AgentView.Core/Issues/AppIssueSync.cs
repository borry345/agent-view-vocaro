using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Issues;

/// <summary>R43/R46: mirrors the hook silence verdict into the issue book. UI thread only.</summary>
public static class AppIssueSync
{
    /// <summary>Summary key: a session handshake got no hook event.</summary>
    public const string HookSilentHandshake = "ui.issue.hook_silent_handshake";

    /// <summary>Summary key: a finished tool had no matching hook event.</summary>
    public const string HookSilentActivity = "ui.issue.hook_silent_activity";

    /// <summary>Summary key: the install check found the hooks broken.</summary>
    public const string HookSilentInstall = "ui.issue.hook_silent_install";

    private static readonly IReadOnlyList<KeyValuePair<string, string>> NoArgs = Array.Empty<KeyValuePair<string, string>>();

    /// <summary>Raises the issues the view says are true and resolves the silence issues it no longer does (null = none true).</summary>
    public static void HookSilence(AppIssueBook book, HookSilenceView? view, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(book);
        Apply(book, HookSilentHandshake, view?.Handshake ?? false, nowMs);
        Apply(book, HookSilentActivity, view?.Activity ?? false, nowMs);
    }

    /// <summary>F16 install check: raised while the hooks are broken (HookInstaller.IsBroken), resolved otherwise.</summary>
    public static void InstallCheck(AppIssueBook book, bool broken, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(book);
        Apply(book, HookSilentInstall, broken, nowMs);
    }

    private static void Apply(AppIssueBook book, string key, bool active, long nowMs)
    {
        if (active)
        {
            book.Raise(AppIssueKind.HookSilent, key, NoArgs, nowMs);
            return;
        }

        foreach (string id in book.Items.Where(i => !i.Resolved && i.Kind == AppIssueKind.HookSilent && i.SummaryKey == key).Select(i => i.Id).ToList())
        {
            book.Resolve(id, nowMs);
        }
    }
}
