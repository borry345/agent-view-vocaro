using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>R16 chronicle eligibility, the single rule used by Engine and CatchupRunner (F11).</summary>
public static class ChronicleRules
{
    /// <summary>
    /// Part of R16 decidable from the change and the assignment alone: main unit only (Aid null), real character only
    /// (assignment.CharId not null), and the change kind is Opened (session_start), Closed (session_end) or FirstWait.
    /// The per-round flags (start_recorded, first_wait_recorded) need the overload with the session link.
    /// </summary>
    public static bool ChronicleEligible(SessionChange change, Assignment? assignment)
    {
        if (change is null || assignment?.CharId is null || change.Aid is not null)
        {
            return false;
        }

        return change.Kind is ChangeKind.Opened or ChangeKind.Closed or ChangeKind.FirstWait;
    }

    /// <summary>
    /// Full R16 with the save link of the same assignment round: session_start once per assign_seq (not again for a resumed link
    /// whose start is recorded), session_end only when that round's start was recorded, first_wait once per assign_seq.
    /// A link of another assign_seq counts as absent.
    /// </summary>
    public static bool ChronicleEligible(SessionChange change, Assignment? assignment, SessionLink? link)
    {
        if (!ChronicleEligible(change, assignment))
        {
            return false;
        }

        SessionLink? round = link is not null && link.AssignSeq == assignment!.AssignSeq && link.CharId == assignment.CharId ? link : null;
        return change.Kind switch
        {
            ChangeKind.Opened => round is null || !round.StartRecorded,
            ChangeKind.Closed => round is not null && round.StartRecorded,
            ChangeKind.FirstWait => round is null || !round.FirstWaitRecorded,
            _ => false,
        };
    }
}
