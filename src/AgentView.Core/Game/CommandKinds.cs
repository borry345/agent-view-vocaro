namespace AgentView.Core.Game;

/// <summary>
/// Command.Kind values understood by Engine.Command (I5 sends these). Argument rules:
/// <list type="table">
/// <listheader><term>Kind</term><description>Arguments and notes</description></listheader>
/// <item><term>talk</term><description>CharId.</description></item>
/// <item><term>pet</term><description>CharId.</description></item>
/// <item><term>snack</term><description>CharId; economy.snack_cost is charged only for a Normal or Like reaction.</description></item>
/// <item><term>gift</term><description>CharId, TargetId = items.json id; the item is consumed only when accepted.</description></item>
/// <item><term>gift_furniture</term><description>CharId, TargetId = furniture instance iid (bought, stored, no owner).</description></item>
/// <item><term>assign</term><description>CharId, TargetId = sid of an open session; its holder, if any, gets the old character.</description></item>
/// <item><term>cheer</term><description>TargetId = R9 unit instance id; the unit must be working, else cheer.not_working.</description></item>
/// <item><term>rename</term><description>CharId, Text.</description></item>
/// <item><term>favorite</term><description>CharId (toggle).</description></item>
/// <item><term>buy_furniture</term><description>TargetId = furniture.json id.</description></item>
/// <item><term>buy_item</term><description>TargetId = items.json id, Quantity.</description></item>
/// <item><term>recruit</term><description>TargetId = picked character id or null (required while the roster after recruiting is within pick_until_roster_size).</description></item>
/// <item><term>start_upgrade</term><description>No arguments.</description></item>
/// <item><term>place</term><description>TargetId = iid, Slot.</description></item>
/// <item><term>unplace</term><description>TargetId = iid.</description></item>
/// </list>
/// Unknown kinds return command.unknown; a null-character or non-member target returns tx.invalid_target.
/// The reaction of an interaction is in Engine.Snapshot().LastReaction.
/// Preview: Engine.Preview(cmd) supports every kind above and returns the same (Ok, ReasonKey, Cost) decision as Command
/// without side effects (use it for disabled-button reasons, TA5-1); reaction kinds (refuse/full/invalid) are not previewed.
/// </summary>
public static class CommandKinds
{
    /// <summary>Talk to CharId.</summary>
    public const string Talk = "talk";

    /// <summary>Feed the basic snack to CharId (pays economy.snack_cost when accepted).</summary>
    public const string Snack = "snack";

    /// <summary>Pet CharId.</summary>
    public const string Pet = "pet";

    /// <summary>Gift a snack item TargetId (items.json id) to CharId.</summary>
    public const string Gift = "gift";

    /// <summary>Gift a bought stored furniture TargetId (instance iid) to CharId.</summary>
    public const string GiftFurniture = "gift_furniture";

    /// <summary>Give the session TargetId the character CharId.</summary>
    public const string Assign = "assign";

    /// <summary>Cheer the working unit whose instance id (R9) is TargetId.</summary>
    public const string Cheer = "cheer";

    /// <summary>Rename CharId to Text.</summary>
    public const string Rename = "rename";

    /// <summary>Toggle CharId as favorite.</summary>
    public const string Favorite = "favorite";

    /// <summary>Buy one furniture TargetId (furniture.json id).</summary>
    public const string BuyFurniture = "buy_furniture";

    /// <summary>Buy Quantity of snack item TargetId.</summary>
    public const string BuyItem = "buy_item";

    /// <summary>Recruit; TargetId = picked character id (required while the roster after recruiting is within pick_until_roster_size).</summary>
    public const string Recruit = "recruit";

    /// <summary>Start the dorm upgrade to the next grade.</summary>
    public const string StartUpgrade = "start_upgrade";

    /// <summary>Place furniture TargetId (iid) at Slot.</summary>
    public const string Place = "place";

    /// <summary>Move furniture TargetId (iid) to storage.</summary>
    public const string Unplace = "unplace";
}
