namespace AgentView.Core.Game;

/// <summary>strings.ko.json keys returned in TxResult.ReasonKey (5c error rule). Keys marked "new" are not in the data yet.</summary>
internal static class ReasonKeys
{
    public const string InsufficientFunds = "tx.insufficient_funds";
    public const string DormBusy = "dorm.busy";
    public const string DormMaxGrade = "dorm.max_grade";
    public const string RecruitNoCandidates = "recruit.no_candidates";
    public const string RecruitRosterFull = "recruit.roster_full";
    public const string RecruitPickRequired = "recruit.pick_required";
    public const string PlaceSlotMismatch = "place.slot_mismatch";
    public const string GiftNotAllowed = "gift.not_allowed";

    // New keys (requested in the I4 report).
    public const string InvalidTarget = "tx.invalid_target";
    public const string RecruitInvalidPick = "recruit.invalid_pick";
    public const string CheerNotWorking = "cheer.not_working";
    public const string UnknownCommand = "command.unknown";
}
