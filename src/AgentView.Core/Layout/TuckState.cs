using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>
/// R38: tucked cards. A key is the char_id of a real character or the sid of a null card. A tuck lasts for the card's current
/// session only. UI thread only; the caller marks the save dirty when anything changed.
/// </summary>
public sealed class TuckState
{
    private readonly HashSet<string> _chars = new(StringComparer.Ordinal);
    private readonly HashSet<string> _nullSids = new(StringComparer.Ordinal);

    /// <summary>Every tucked key.</summary>
    public IReadOnlyCollection<string> Keys => _chars.Concat(_nullSids).ToList();

    /// <summary>Restores the state from the save.</summary>
    public static TuckState FromSave(SaveTucked s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var t = new TuckState();
        t._chars.UnionWith(s.Chars);
        t._nullSids.UnionWith(s.NullSids);
        return t;
    }

    /// <summary>Content for the save.</summary>
    public SaveTucked ToSave() => new()
    {
        Chars = _chars.OrderBy(k => k, StringComparer.Ordinal).ToList(),
        NullSids = _nullSids.OrderBy(k => k, StringComparer.Ordinal).ToList(),
    };

    /// <summary>Tucks the card; <paramref name="isNullSid"/> marks a null card key (a sid). True when the set changed.</summary>
    public bool Tuck(string key, bool isNullSid = false) => (isNullSid ? _nullSids : _chars).Add(key);

    /// <summary>Unfolds the card. True when the set changed.</summary>
    public bool Untuck(string key) => _chars.Remove(key) | _nullSids.Remove(key);

    /// <summary>After a load: drops tucked null sids that have no card in the first snapshot. True when the set changed.</summary>
    public bool PruneNullSids(BandCards current)
    {
        ArgumentNullException.ThrowIfNull(current);
        IReadOnlyList<SessionCard> cards = current.Members ?? current.Visible;
        return _nullSids.RemoveWhere(sid => !cards.Any(c => c.IsNull && c.Sid == sid)) > 0;
    }

    /// <summary>Unfolds everything.</summary>
    public void Clear()
    {
        _chars.Clear();
        _nullSids.Clear();
    }

    /// <summary>
    /// Compares two builds and unfolds what the rules release: calling turning true, the session closing, a resting card getting
    /// a session. A null card replaced by a real character hands its tuck to the char_id (not a release). Returns released keys.
    /// </summary>
    public IReadOnlyList<string> AutoRelease(BandCards previous, BandCards current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        IReadOnlyList<SessionCard> before = previous.Members ?? previous.Visible;
        IReadOnlyList<SessionCard> after = current.Members ?? current.Visible;
        var released = new List<string>();

        foreach (string sid in _nullSids.ToList())
        {
            SessionCard? was = before.FirstOrDefault(c => c.IsNull && c.Sid == sid);
            SessionCard? now = after.FirstOrDefault(c => c.Sid == sid && c.Kind == CardKind.Session);
            if (was is not null && now is { CharId: { } charId, IsNull: false })
            {
                _nullSids.Remove(sid);
                _chars.Add(charId);
            }
        }

        foreach (string key in Keys)
        {
            bool isNull = _nullSids.Contains(key);
            SessionCard? was = before.FirstOrDefault(c => KeyOf(c) == key);
            SessionCard? now = after.FirstOrDefault(c => KeyOf(c) == key);
            if (was is null || ShouldRelease(was, now))
            {
                if (was is not null)
                {
                    (isNull ? _nullSids : _chars).Remove(key);
                    released.Add(key);
                }
            }
        }

        return released;
    }

    private static string? KeyOf(SessionCard c) => c.IsNull ? c.Sid : c.CharId;

    private static bool ShouldRelease(SessionCard was, SessionCard? now)
    {
        if (was.Kind == CardKind.Idle)
        {
            return now is { Kind: CardKind.Session };
        }

        bool wasOpen = was.State is not UnitState.OffDuty;
        if (wasOpen && (now is null || now.Kind == CardKind.Idle || now.State == UnitState.OffDuty))
        {
            return true;
        }

        return now is not null && now.Calling && !was.Calling;
    }
}
