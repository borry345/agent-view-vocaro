using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Assign;

/// <summary>F2 / R5: the only session-to-character assignment decider. UI thread only, no locking (TECH 5c).
/// A real character serves at most one open session; CharId null is the null character (no limit).</summary>
public sealed class Assigner
{
    private readonly Dictionary<string, string> _regulars;
    private readonly Dictionary<string, Slot> _slots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _holderOf = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _lastSeq = new(StringComparer.Ordinal);
    private List<AssignableChar> _assignable;
    private IReadOnlyList<Favorite> _favorites;
    private long _openCounter;

    /// <summary>Creates the assigner. favorites is read live on every pick until SetFavorites replaces it (Engine passes the
    /// save list it keeps mutating); regulars is copied and then updated on every close whose final holder is a real character.</summary>
    public Assigner(IReadOnlyList<AssignableChar> assignable, IReadOnlyList<Favorite> favorites,
                    IReadOnlyDictionary<string, string> regulars)
    {
        ArgumentNullException.ThrowIfNull(assignable);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(regulars);
        _assignable = assignable.ToList();
        _favorites = favorites;
        _regulars = new Dictionary<string, string>(regulars, StringComparer.Ordinal);
    }

    /// <summary>Replaces the assignable list (roster minus orphans). Current holders are kept even if they left the list (F4).</summary>
    public void SetAssignable(IReadOnlyList<AssignableChar> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        _assignable = list.ToList();
    }

    /// <summary>Replaces the favorites list (most recent first by AtMs); it is read live on every pick.</summary>
    public void SetFavorites(IReadOnlyList<Favorite> favorites)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        _favorites = favorites;
    }

    /// <summary>Assigns an opened session. Priority: free favorite (latest first) -> free folder regular -> free by join order -> null.
    /// cut_at_ms: LiveNew = null; StartupInflight / Reopen = ts. Resumed keeps a restored link (char, assign_seq, assigned_at) and sets
    /// cut_at_ms = ts; without a restored link it behaves like StartupInflight. Throws when the session is already open (except Resumed).</summary>
    public Assignment OnOpened(string sid, string cwd, long ts, AssignOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(sid);
        ArgumentNullException.ThrowIfNull(cwd);

        if (_slots.TryGetValue(sid, out Slot? existing) && existing.IsOpen)
        {
            if (origin != AssignOrigin.Resumed)
            {
                throw new InvalidOperationException($"Session '{sid}' is already open; close it before opening it again.");
            }

            existing.CutAtMs = ts;
            return existing.ToAssignment();
        }

        long? cutAt = origin == AssignOrigin.LiveNew ? null : ts;
        string cwdKey = FolderKeys.CwdKey(cwd);
        string? charId = Pick(cwdKey);
        var slot = new Slot(sid, cwdKey)
        {
            CharId = charId,
            AssignSeq = NextSeq(sid),
            AssignedAtMs = ts,
            CutAtMs = cutAt,
            NullSinceMs = charId == null ? ts : null,
            OpenOrder = ++_openCounter,
            IsOpen = true,
        };
        _slots[sid] = slot;
        if (charId != null)
        {
            _holderOf[charId] = sid;
        }

        AssertInvariant();
        return slot.ToAssignment();
    }

    /// <summary>Closes an open session and frees its character. When the final holder is a real character and the session has a
    /// cwd key, the folder regular of that key becomes the character (SPEC F2 172) and Release.RegularCwdKey names the key;
    /// otherwise RegularCwdKey is null. Throws when the session is not open.</summary>
    public Release OnClosed(string sid, long ts)
    {
        ArgumentNullException.ThrowIfNull(sid);
        if (!_slots.TryGetValue(sid, out Slot? slot) || !slot.IsOpen)
        {
            throw new InvalidOperationException($"Session '{sid}' is not open; only an open session can be closed.");
        }

        slot.IsOpen = false;
        slot.ClosedAtMs = ts;
        string? regularKey = null;
        if (slot.CharId != null)
        {
            _holderOf.Remove(slot.CharId);
            if (slot.CwdKey.Length > 0)
            {
                _regulars[slot.CwdKey] = slot.CharId;
                regularKey = slot.CwdKey;
            }
        }

        AssertInvariant();
        return new Release(sid, slot.CharId, slot.AssignSeq, ts, regularKey);
    }

    /// <summary>Replaces null sessions with free real characters, oldest null session first; the priority rules only choose
    /// which free character. Each replacement gets a new assign_seq and cut_at_ms = ts. Returns the replacements in order.</summary>
    public IReadOnlyList<Assignment> FillVacancies(long ts)
    {
        var result = new List<Assignment>();
        IEnumerable<Slot> nullSlots = _slots.Values
            .Where(s => s.IsOpen && s.CharId == null)
            .OrderBy(s => s.NullSinceMs)
            .ThenBy(s => s.OpenOrder)
            .ToList();
        foreach (Slot slot in nullSlots)
        {
            string? charId = Pick(slot.CwdKey);
            if (charId == null)
            {
                break;
            }

            slot.CharId = charId;
            slot.AssignSeq = NextSeq(slot.Sid);
            slot.AssignedAtMs = ts;
            slot.CutAtMs = ts;
            slot.NullSinceMs = null;
            _holderOf[charId] = slot.Sid;
            result.Add(slot.ToAssignment());
        }

        AssertInvariant();
        return result;
    }

    /// <summary>The user picks the character of an open session. A session already holding it takes the old one (a swap).
    /// Each changed session gets a new assign_seq and cut_at_ms = ts; the result is empty when nothing changes.</summary>
    public IReadOnlyList<Assignment> Reassign(string sid, string charId, long ts)
    {
        ArgumentNullException.ThrowIfNull(sid);
        ArgumentNullException.ThrowIfNull(charId);
        if (!_slots.TryGetValue(sid, out Slot? slot) || !slot.IsOpen)
        {
            throw new InvalidOperationException($"Session '{sid}' is not open; only an open session can be reassigned.");
        }

        if (slot.CharId == charId)
        {
            return Array.Empty<Assignment>();
        }

        string? old = slot.CharId;
        var changed = new List<Slot> { slot };
        if (_holderOf.TryGetValue(charId, out string? holder))
        {
            Slot other = _slots[holder];
            other.CharId = old;
            changed.Add(other);
        }

        if (old != null)
        {
            _holderOf.Remove(old);
        }

        slot.CharId = charId;
        foreach (Slot s in changed)
        {
            s.AssignSeq = NextSeq(s.Sid);
            s.AssignedAtMs = ts;
            s.CutAtMs = ts;
            s.NullSinceMs = s.CharId == null ? ts : null;
            if (s.CharId != null)
            {
                _holderOf[s.CharId] = s.Sid;
            }
        }

        AssertInvariant();
        return changed.Select(s => s.ToAssignment()).ToList();
    }

    /// <summary>R5 payout target: a real character serves sid AND (cut_at_ms is null OR ts >= cut_at_ms). For a closed session the
    /// last assignment still answers for messages up to the close time (late reads of the final turn). Baseline and dedupe windows
    /// are checked elsewhere.</summary>
    public bool IsReal(string sid, long ts)
    {
        ArgumentNullException.ThrowIfNull(sid);
        if (!_slots.TryGetValue(sid, out Slot? slot) || slot.CharId == null)
        {
            return false;
        }

        if (slot.CutAtMs is long cut && ts < cut)
        {
            return false;
        }

        return slot.IsOpen || ts <= slot.ClosedAtMs;
    }

    /// <summary>Restores links of sessions that were still open (not off duty) when the app stopped. Each becomes an open assignment
    /// holding its stored character (even an orphan) with the stored assign_seq and cut_at; a later OnOpened(Resumed) sets the new cut.
    /// The caller passes only links of sessions that are still open. A link whose sid is open or whose character is already held is skipped.
    /// Returns the restored assignments in restore order (5.2 lists void; callers may ignore the result).</summary>
    public IReadOnlyList<Assignment> RestoreLinks(IReadOnlyDictionary<string, SessionLink> sessionLinks)
    {
        ArgumentNullException.ThrowIfNull(sessionLinks);
        var restored = new List<Assignment>();
        IEnumerable<KeyValuePair<string, SessionLink>> ordered = sessionLinks
            .OrderBy(p => p.Value.AssignedAt)
            .ThenBy(p => p.Key, StringComparer.Ordinal);
        foreach (KeyValuePair<string, SessionLink> pair in ordered)
        {
            string sid = pair.Key;
            SessionLink link = pair.Value;
            if (_slots.TryGetValue(sid, out Slot? open) && open.IsOpen)
            {
                continue;
            }

            if (_holderOf.ContainsKey(link.CharId))
            {
                continue;
            }

            _slots[sid] = new Slot(sid, link.CwdKey)
            {
                CharId = link.CharId,
                AssignSeq = link.AssignSeq,
                AssignedAtMs = link.AssignedAt,
                CutAtMs = link.CutAt,
                NullSinceMs = null,
                OpenOrder = ++_openCounter,
                IsOpen = true,
            };
            _holderOf[link.CharId] = sid;
            _lastSeq[sid] = Math.Max(_lastSeq.GetValueOrDefault(sid), link.AssignSeq);
            restored.Add(_slots[sid].ToAssignment());
        }

        AssertInvariant();
        return restored;
    }

    private string? Pick(string cwdKey)
    {
        var assignableIds = new HashSet<string>(_assignable.Select(a => a.CharId), StringComparer.Ordinal);
        string? favorite = FavoritesFree(assignableIds);
        if (favorite != null)
        {
            return favorite;
        }

        string? regular = RegularOf(cwdKey, assignableIds);
        return regular ?? IdleByJoinOrder();
    }

    private string? FavoritesFree(HashSet<string> assignableIds)
    {
        IEnumerable<Favorite> latestFirst = _favorites
            .Select((favorite, index) => (favorite, index))
            .OrderByDescending(p => p.favorite.AtMs)
            .ThenBy(p => p.index)
            .Select(p => p.favorite);
        foreach (Favorite favorite in latestFirst)
        {
            if (assignableIds.Contains(favorite.CharId) && !_holderOf.ContainsKey(favorite.CharId))
            {
                return favorite.CharId;
            }
        }

        return null;
    }

    private string? RegularOf(string cwdKey, HashSet<string> assignableIds)
    {
        if (cwdKey.Length == 0 || !_regulars.TryGetValue(cwdKey, out string? regular))
        {
            return null;
        }

        return assignableIds.Contains(regular) && !_holderOf.ContainsKey(regular) ? regular : null;
    }

    private string? IdleByJoinOrder()
    {
        return _assignable
            .OrderBy(a => a.JoinSeq)
            .ThenBy(a => a.CharId, StringComparer.Ordinal)
            .Select(a => a.CharId)
            .FirstOrDefault(id => !_holderOf.ContainsKey(id));
    }

    private int NextSeq(string sid)
    {
        int next = _lastSeq.GetValueOrDefault(sid) + 1;
        _lastSeq[sid] = next;
        return next;
    }

    // TA2-2: char -> sid has at most one open session per real character (checked in debug builds after every mutation).
    [Conditional("DEBUG")]
    private void AssertInvariant()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Slot slot in _slots.Values)
        {
            if (!slot.IsOpen || slot.CharId == null)
            {
                continue;
            }

            if (!seen.Add(slot.CharId) || !_holderOf.TryGetValue(slot.CharId, out string? holder) || holder != slot.Sid)
            {
                throw new InvalidOperationException($"Assignment invariant broken for character '{slot.CharId}'.");
            }
        }

        if (seen.Count != _holderOf.Count)
        {
            throw new InvalidOperationException("Assignment invariant broken: holder index has stale entries.");
        }
    }

    private sealed class Slot
    {
        public Slot(string sid, string cwdKey)
        {
            Sid = sid;
            CwdKey = cwdKey;
        }

        public string Sid { get; }

        public string CwdKey { get; }

        public string? CharId { get; set; }

        public int AssignSeq { get; set; }

        public long AssignedAtMs { get; set; }

        public long? CutAtMs { get; set; }

        public long? NullSinceMs { get; set; }

        public long OpenOrder { get; set; }

        public bool IsOpen { get; set; }

        public long ClosedAtMs { get; set; }

        public Assignment ToAssignment() => new(Sid, CharId, AssignedAtMs, AssignSeq, CutAtMs);
    }
}
