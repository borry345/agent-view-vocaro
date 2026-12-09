using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Sessions;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// SaveModel (persistent part) plus the runtime objects built from it (TECH 5.2 CatchupRunner row). Engine owns one instance;
/// catch-up writes its results into the same SaveModel. Also keeps the open-session assignment map and the save bookkeeping
/// for session_links / null_sessions / folder_regulars so Engine and CatchupRunner apply the same rules (F2, R18).
/// UI thread only, no locking.
/// </summary>
public sealed class GameState
{
    private readonly Dictionary<string, Assignment> _assignments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _linkExpiry = new(StringComparer.Ordinal);

    /// <summary>Bundles the save, data and runtime objects; all arguments are required.</summary>
    public GameState(SaveModel save, GameData data, SessionTracker sessions, Assigner assigner, Economy economy,
                     Roster roster, CharacterSim characters, Chronicle chronicle)
    {
        Save = save ?? throw new ArgumentNullException(nameof(save));
        Data = data ?? throw new ArgumentNullException(nameof(data));
        Sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        Assigner = assigner ?? throw new ArgumentNullException(nameof(assigner));
        Economy = economy ?? throw new ArgumentNullException(nameof(economy));
        Roster = roster ?? throw new ArgumentNullException(nameof(roster));
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
        Chronicle = chronicle ?? throw new ArgumentNullException(nameof(chronicle));
    }

    /// <summary>The save model (same instance Engine received).</summary>
    public SaveModel Save { get; }

    /// <summary>Validated content data.</summary>
    public GameData Data { get; }

    /// <summary>R1 session state machine.</summary>
    public SessionTracker Sessions { get; }

    /// <summary>F2 assignment decider.</summary>
    public Assigner Assigner { get; }

    /// <summary>Currency, recruit, dorm and furniture rules.</summary>
    public Economy Economy { get; }

    /// <summary>Roster and orphan rules.</summary>
    public Roster Roster { get; }

    /// <summary>Mood, affection, xp and interactions.</summary>
    public CharacterSim Characters { get; }

    /// <summary>Chronicle log and subtitles.</summary>
    public Chronicle Chronicle { get; }

    /// <summary>How long a closed session's link is kept: off-duty overlay + T (R18).</summary>
    public long LinkKeepMs => (Data.Timing.OffDutyOverlayMin + (long)Data.Timing.OffDutyThresholdMin) * 60_000L;

    /// <summary>Current assignment of every open session by sid (null CharId = null character).</summary>
    public IReadOnlyDictionary<string, Assignment> Assignments => _assignments;

    /// <summary>
    /// Records an assignment result (OnOpened or FillVacancies) in the runtime map and the save: a real character gets a
    /// session link (flags reset when assign_seq changes, kept for the same assign_seq = resumed), the null character gets a
    /// null_sessions entry. cwd is the session's first observed cwd ("" when unknown).
    /// </summary>
    public void OnAssigned(Assignment assignment, string cwd)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        ArgumentNullException.ThrowIfNull(cwd);
        string sid = assignment.Sid;
        _assignments[sid] = assignment;
        _linkExpiry.Remove(sid);
        if (assignment.CharId is null)
        {
            Save.SessionLinks.Remove(sid);
            if (!Save.NullSessions.Any(n => n.Sid == sid))
            {
                Save.NullSessions.Add(new NullSession(sid, cwd.Length == 0 ? null : cwd, assignment.AssignedAtMs));
            }

            return;
        }

        Save.NullSessions.RemoveAll(n => n.Sid == sid);
        if (Save.SessionLinks.TryGetValue(sid, out SessionLink? existing)
            && existing.AssignSeq == assignment.AssignSeq && existing.CharId == assignment.CharId)
        {
            Save.SessionLinks[sid] = existing with { CutAt = assignment.CutAtMs };
            return;
        }

        Save.SessionLinks[sid] = new SessionLink(assignment.CharId, assignment.AssignSeq, assignment.AssignedAtMs,
                                                 assignment.CutAtMs, false, false, FolderKeys.CwdKey(cwd));
    }

    /// <summary>
    /// Records an off-duty release: drops the runtime assignment and the null_sessions entry, updates folder_regulars when the
    /// final holder is real (key = release.RegularCwdKey, else the cwd key of cwd), and schedules the session link for deletion
    /// at ts + off-duty overlay + T (R18). Returns the folder key that was updated, or null.
    /// </summary>
    public string? OnReleased(Release release, string? cwd)
    {
        ArgumentNullException.ThrowIfNull(release);
        string sid = release.Sid;
        _assignments.Remove(sid);
        Save.NullSessions.RemoveAll(n => n.Sid == sid);
        string? cwdKey = release.RegularCwdKey
                         ?? (release.CharId is not null && !string.IsNullOrEmpty(cwd) ? FolderKeys.CwdKey(cwd) : null);
        string? updated = null;
        if (release.CharId is not null && !string.IsNullOrEmpty(cwdKey))
        {
            Save.FolderRegulars[cwdKey] = release.CharId;
            updated = cwdKey;
        }

        if (Save.SessionLinks.ContainsKey(sid))
        {
            _linkExpiry[sid] = release.Ts + LinkKeepMs;
        }

        return updated;
    }

    /// <summary>
    /// After a restart the runtime deletion schedule is empty, so links of sessions that are not open would stay in the save
    /// forever (PM decision 7). Schedules every link whose sid has no open assignment for deletion at now + overlay + T,
    /// keeping schedules that already exist. Returns the number of links newly scheduled.
    /// </summary>
    public int ScheduleOrphanLinkExpiry(long now)
    {
        int scheduled = 0;
        foreach (string sid in Save.SessionLinks.Keys)
        {
            if (!_assignments.ContainsKey(sid) && !_linkExpiry.ContainsKey(sid))
            {
                _linkExpiry[sid] = now + LinkKeepMs;
                scheduled++;
            }
        }

        return scheduled;
    }

    /// <summary>Fills the cwd_key of an open real session's link when it was opened without a cwd (cwd learned later from a
    /// transcript poll, N22). No-op when the link already has a key or cwd is empty.</summary>
    public void FillLinkCwd(string sid, string cwd)
    {
        ArgumentNullException.ThrowIfNull(sid);
        if (string.IsNullOrEmpty(cwd) || !_assignments.ContainsKey(sid)
            || !Save.SessionLinks.TryGetValue(sid, out SessionLink? link) || link.CwdKey.Length > 0)
        {
            return;
        }

        Save.SessionLinks[sid] = link with { CwdKey = FolderKeys.CwdKey(cwd) };
    }

    /// <summary>Sets start_recorded of the sid's link (no-op without a link).</summary>
    public void MarkStartRecorded(string sid)
    {
        if (Save.SessionLinks.TryGetValue(sid, out SessionLink? link))
        {
            Save.SessionLinks[sid] = link with { StartRecorded = true };
        }
    }

    /// <summary>Sets first_wait_recorded of the sid's link (no-op without a link).</summary>
    public void MarkFirstWaitRecorded(string sid)
    {
        if (Save.SessionLinks.TryGetValue(sid, out SessionLink? link))
        {
            Save.SessionLinks[sid] = link with { FirstWaitRecorded = true };
        }
    }

    /// <summary>Deletes links of closed sessions whose overlay + T period ended at or before now; returns the deleted count.</summary>
    public int ExpireLinks(long now)
    {
        List<string> due = _linkExpiry.Where(p => p.Value <= now).Select(p => p.Key).ToList();
        foreach (string sid in due)
        {
            _linkExpiry.Remove(sid);
            if (!_assignments.ContainsKey(sid))
            {
                Save.SessionLinks.Remove(sid);
            }
        }

        return due.Count;
    }
}
