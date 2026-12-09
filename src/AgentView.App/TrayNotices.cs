using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Layout;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>One tray notice: the unit that newly became asking or permission while the band was hidden.</summary>
internal sealed record TrayNotice(string Sid, string? Aid, string? CharId, int UnitNumber, UnitState State);

/// <summary>
/// Tray notice bookkeeping (F13 tray, TA13-3 logic part). Each unit (sid + aid) is notified once per entry into asking or
/// permission while the band is hidden; leaving the state re-arms it. The badge is the R20 bubble of the most urgent waiting
/// state (permission before asking) while the band is hidden. Folder names are never part of a notice (R12).
/// </summary>
internal sealed class TrayNotices
{
    private readonly Dictionary<string, UnitState> _last = new(StringComparer.Ordinal);
    private readonly HashSet<string> _notified = new(StringComparer.Ordinal);

    /// <summary>Feeds one snapshot; returns the notices to show now (empty while the band is visible).</summary>
    public IReadOnlyList<TrayNotice> Update(BandModel model, bool bandHidden)
    {
        ArgumentNullException.ThrowIfNull(model);
        var charBySid = model.Assignments.ToDictionary(a => a.Sid, a => a.CharId, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var notices = new List<TrayNotice>();
        foreach (SessionView s in model.Sessions)
        {
            foreach (UnitStateView u in s.Units)
            {
                string unitKey = s.Sid + "|" + (u.Aid ?? string.Empty);
                seen.Add(unitKey);
                UnitState state = u.Aid is null ? s.DisplayState ?? s.MainState : u.State;
                string key = KeyOf(s.Sid, u.Aid, state);
                bool waiting = state is UnitState.Asking or UnitState.Permission;
                bool changed = !_last.TryGetValue(unitKey, out UnitState prev) || prev != state;
                _last[unitKey] = state;
                if (!waiting)
                {
                    _notified.RemoveWhere(k => k.StartsWith(unitKey + "|", StringComparison.Ordinal));
                    continue;
                }

                if (changed)
                {
                    _notified.RemoveWhere(k => k.StartsWith(unitKey + "|", StringComparison.Ordinal) && k != key);
                }

                if (bandHidden && _notified.Add(key))
                {
                    notices.Add(new TrayNotice(s.Sid, u.Aid, charBySid.GetValueOrDefault(s.Sid), u.UnitNumber, state));
                }
                else if (!bandHidden)
                {
                    // Seen while visible: the user already sees the bubble, so no notice for this entry later either.
                    _notified.Add(key);
                }
            }
        }

        foreach (string gone in _last.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _last.Remove(gone);
            _notified.RemoveWhere(k => k.StartsWith(gone + "|", StringComparison.Ordinal));
        }

        return notices;
    }

    /// <summary>R20 bubble text of the most urgent waiting unit while hidden, or null (plain icon).</summary>
    public static string? Badge(BandModel model, bool bandHidden, UiConfig ui)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!bandHidden)
        {
            return null;
        }

        var states = model.Sessions.SelectMany(s => s.Units.Select(u => u.Aid is null ? s.DisplayState ?? s.MainState : u.State)).ToList();
        if (states.Contains(UnitState.Permission))
        {
            return Bubbles.BubbleFor(UnitState.Permission, ui);
        }

        return states.Contains(UnitState.Asking) ? Bubbles.BubbleFor(UnitState.Asking, ui) : null;
    }

    private static string KeyOf(string sid, string? aid, UnitState state) => sid + "|" + (aid ?? string.Empty) + "|" + Bubbles.StateId(state);
}
