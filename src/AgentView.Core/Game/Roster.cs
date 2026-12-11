using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>F4 / R14 roster over save roster[]: members, orphan check (id missing from the pool) and recruit candidates.
/// Orphans stay in the save untouched; they are only flagged at runtime.</summary>
public sealed class Roster
{
    private readonly GameData _data;
    private readonly SaveModel _save;
    private readonly HashSet<string> _pool;
    private readonly HashSet<string>? _recruitable;

    /// <summary>Creates the roster view over save.Roster with the pool from characters.json.</summary>
    public Roster(GameData data, SaveModel save, IReadOnlyCollection<string>? recruitable = null)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _pool = new HashSet<string>(data.Characters.Characters.Select(c => c.Id), StringComparer.Ordinal);
        _recruitable = recruitable is null ? null : new HashSet<string>(recruitable, StringComparer.Ordinal);
    }

    /// <summary>Members in join order; orphans are left out unless includeOrphans is true.</summary>
    public IReadOnlyList<RosterEntry> Members(bool includeOrphans = false)
    {
        return _save.Roster
            .OrderBy(m => m.JoinSeq)
            .Select(m => new RosterEntry(m.CharId, m.JoinSeq, m.JoinedAt, m.SkinId, m.DisplayName, IsOrphan(m.CharId)))
            .Where(e => includeOrphans || !e.IsOrphan)
            .ToList();
    }

    /// <summary>Appends a pool character with the next join_seq and its default skin. Throws for an id outside the pool or
    /// already on the roster (callers check Candidates first; this is a programming error, not a user failure).</summary>
    public void Add(string charId, long now)
    {
        ArgumentNullException.ThrowIfNull(charId);
        CharacterDef def = _data.Characters.Characters.FirstOrDefault(c => c.Id == charId)
                           ?? throw new InvalidOperationException($"Character '{charId}' is not in the pool.");
        if (_save.Roster.Any(m => m.CharId == charId))
        {
            throw new InvalidOperationException($"Character '{charId}' is already on the roster.");
        }

        int nextSeq = _save.Roster.Count == 0 ? 1 : _save.Roster.Max(m => m.JoinSeq) + 1;
        _save.Roster.Add(new SaveRosterMember
        {
            CharId = charId,
            JoinSeq = nextSeq,
            JoinedAt = now,
            SkinId = def.DefaultSkin,
            DisplayName = null,
        });
    }

    /// <summary>R14: true when the id is not in the current pool.</summary>
    public bool IsOrphan(string charId)
    {
        ArgumentNullException.ThrowIfNull(charId);
        return !_pool.Contains(charId);
    }

    /// <summary>Recruit candidates: pool characters not on the roster, in pool order; only the recruitable ones when given.</summary>
    public IReadOnlyList<string> Candidates()
    {
        var onRoster = new HashSet<string>(_save.Roster.Select(m => m.CharId), StringComparer.Ordinal);
        return _data.Characters.Characters.Select(c => c.Id).Where(id => !onRoster.Contains(id) && _recruitable?.Contains(id) != false).ToList();
    }

    /// <summary>Number of non-orphan members (the n of the recruit cost bands and the dorm cap check).</summary>
    public int ActiveCount() => _save.Roster.Count(m => !IsOrphan(m.CharId));

    /// <summary>True when the id is a non-orphan roster member.</summary>
    public bool IsActiveMember(string? charId) =>
        charId is not null && !IsOrphan(charId) && _save.Roster.Any(m => m.CharId == charId);

    /// <summary>Assigner input: roster minus orphans (5c "assign input").</summary>
    public IReadOnlyList<AssignableChar> Assignable() =>
        Members().Select(m => new AssignableChar(m.CharId, m.JoinSeq)).ToList();

    /// <summary>Display name: renamed name, else the pool name string, else the id.</summary>
    public string DisplayNameOf(string charId)
    {
        ArgumentNullException.ThrowIfNull(charId);
        SaveRosterMember? member = _save.Roster.FirstOrDefault(m => m.CharId == charId);
        if (member?.DisplayName is { Length: > 0 } renamed)
        {
            return renamed;
        }

        CharacterDef? def = _data.Characters.Characters.FirstOrDefault(c => c.Id == charId);
        if (def is not null && _data.Strings.Strings.TryGetValue(def.NameKey, out string? name))
        {
            return name;
        }

        return charId;
    }
}
