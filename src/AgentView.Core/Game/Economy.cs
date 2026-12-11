using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AgentView.Core.Logging;
using AgentView.Core.Numerics;
using AgentView.Core.Time;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// The only path for currency changes (F3, F5, F6, F7, 5c serial processing): token conversion, purchases, recruit, dorm
/// upgrade and furniture placement. Every check-then-deduct runs inside one call; user failures return TxResult(Ok: false).
/// Currency additions saturate at long.MaxValue through SaturatingMath (5th revision E). UI thread only.
/// </summary>
public sealed class Economy
{
    /// <summary>Log category of this module (TECH 5c).</summary>
    public const string LogCategory = "Game";

    private const string FloorSlot = "floor";
    private const string WallSlot = "wall";

    // One warning per process (F3): later saturations are silent.
    private static bool _saturationLogged;

    private readonly GameData _data;
    private readonly SaveModel _save;
    private readonly Roster _roster;
    private readonly Random _rng;
    private readonly bool _capByDorm;
    private long _lastNow;

    /// <summary>Creates the economy over the save; rng is the injected source for recruit gacha and gift placement.</summary>
    public Economy(GameData data, SaveModel save, Roster roster, Random rng, bool capByDorm = true)
    {
        _capByDorm = capByDorm;
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
    }

    /// <summary>Current balance.</summary>
    public long Balance => _save.Economy.Balance;

    /// <summary>Character added by the last successful Recruit, or null.</summary>
    public string? LastRecruited { get; private set; }

    /// <summary>
    /// Credits weighted token deltas that pass isReal(sid, ts): increase = floor((remainder + total) / tokens_per_unit), the rest
    /// stays in token_remainder. TokenDelta.Total is already weighted (R2), so no weight is applied here. Returns the currency
    /// units added (saturating).
    /// </summary>
    public long CreditTokens(IReadOnlyList<TokenDelta> deltas, Func<string, long, bool> isReal)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        ArgumentNullException.ThrowIfNull(isReal);
        long total = 0;
        bool saturated = false;
        foreach (TokenDelta delta in deltas)
        {
            if (delta.Total <= 0 || !isReal(delta.Sid, delta.Ts))
            {
                continue;
            }

            total = SaturatingMath.Add(total, delta.Total, out bool s);
            saturated |= s;
        }

        if (total == 0)
        {
            return 0;
        }

        long perUnit = Math.Max(1, _data.Economy.Conversion.TokensPerUnit);
        long pool = SaturatingMath.Add(Math.Max(0, _save.Economy.TokenRemainder), total, out bool s2);
        saturated |= s2;
        long units = pool / perUnit;
        _save.Economy.TokenRemainder = pool % perUnit;
        _save.Economy.Balance = SaturatingMath.Add(Math.Max(0, _save.Economy.Balance), units, out bool s3);
        saturated |= s3;
        if (saturated)
        {
            WarnSaturationOnce();
        }

        return units;
    }

    /// <summary>Checks BuyFurniture without changing anything: unknown or orphan id, then funds. Ok carries the price.</summary>
    public TxResult CanBuyFurniture(string defId)
    {
        ArgumentNullException.ThrowIfNull(defId);
        FurnitureDef? def = DefOf(defId);
        if (def is null)
        {
            return Fail(ReasonKeys.InvalidTarget, 0);
        }

        return CanAfford(def.Price) ? new TxResult(true, null, def.Price) : Fail(ReasonKeys.InsufficientFunds, def.Price);
    }

    /// <summary>Buys one furniture into storage (F7); orphan or unknown ids are refused.</summary>
    public TxResult BuyFurniture(string defId)
    {
        TxResult check = CanBuyFurniture(defId);
        if (!check.Ok)
        {
            return check;
        }

        _save.Economy.Balance -= check.Cost;
        _save.Furniture.Add(new SaveFurnitureItem { Iid = NextFurnitureIid(), DefId = defId, Placed = null, OwnerChar = null, IsDefault = false });
        AppLog.Write(LogLevel.Info, LogCategory, "Bought furniture " + defId + " for " + Num(check.Cost) + ".");
        return check;
    }

    /// <summary>Checks BuyItem without changing anything: unknown id or qty &lt; 1, then funds. Ok carries the total price.</summary>
    public TxResult CanBuyItem(string itemId, int qty = 1)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ItemDef? def = _data.Items.Items.FirstOrDefault(i => i.Id == itemId);
        if (def is null || qty < 1)
        {
            return Fail(ReasonKeys.InvalidTarget, 0);
        }

        long cost = SaturatingMath.Multiply(def.Price, qty, out _);
        return CanAfford(cost) ? new TxResult(true, null, cost) : Fail(ReasonKeys.InsufficientFunds, cost);
    }

    /// <summary>Buys qty snack items into storage; no holding limit (F7).</summary>
    public TxResult BuyItem(string itemId, int qty = 1)
    {
        TxResult check = CanBuyItem(itemId, qty);
        if (!check.Ok)
        {
            return check;
        }

        _save.Economy.Balance -= check.Cost;
        long current = _save.Items.TryGetValue(itemId, out long count) ? Math.Max(0, count) : 0;
        _save.Items[itemId] = SaturatingMath.Add(current, qty, out _);
        AppLog.Write(LogLevel.Info, LogCategory, "Bought item " + itemId + " x" + Num(qty) + ".");
        return check;
    }

    /// <summary>
    /// Checks Recruit without changing anything or drawing random numbers (F5): candidates, dorm cap, pick (required while
    /// n &lt;= pick_until_roster_size, ignored after), funds. Ok carries the cost of n = roster size after recruiting.
    /// </summary>
    public TxResult CanRecruit(string? pick)
    {
        IReadOnlyList<string> candidates = _roster.Candidates();
        if (candidates.Count == 0)
        {
            return Fail(ReasonKeys.RecruitNoCandidates, 0);
        }

        int active = _roster.ActiveCount();
        if (_capByDorm && active >= CurrentGrade().CharCap)
        {
            return Fail(ReasonKeys.RecruitRosterFull, 0);
        }

        int n = active + 1;
        long cost = RecruitCost(n);
        if (PickRequired(n))
        {
            if (pick is null)
            {
                return Fail(ReasonKeys.RecruitPickRequired, cost);
            }

            if (!candidates.Contains(pick))
            {
                return Fail(ReasonKeys.RecruitInvalidPick, cost);
            }
        }

        return CanAfford(cost) ? new TxResult(true, null, cost) : Fail(ReasonKeys.InsufficientFunds, cost);
    }

    /// <summary>Recruit using the last wall time seen by StartUpgrade/CheckUpgrade as joined_at (5.2 signature; prefer the
    /// overload with now).</summary>
    public TxResult Recruit(string? pick) => Recruit(pick, _lastNow);

    /// <summary>
    /// F5 recruit after CanRecruit: n &lt;= pick_until_roster_size adds pick, later recruits ignore pick and draw
    /// rng.Next(candidates). The caller (Engine) runs Assigner.FillVacancies and the recruit chronicle.
    /// </summary>
    public TxResult Recruit(string? pick, long now)
    {
        LastRecruited = null;
        TxResult check = CanRecruit(pick);
        if (!check.Ok)
        {
            return check;
        }

        int n = _roster.ActiveCount() + 1;
        IReadOnlyList<string> candidates = _roster.Candidates();
        string chosen = PickRequired(n) ? pick! : candidates[_rng.Next(candidates.Count)];
        _save.Economy.Balance -= check.Cost;
        _roster.Add(chosen, now);
        LastRecruited = chosen;
        AppLog.Write(LogLevel.Info, LogCategory, "Recruited " + chosen + " as member " + Num(n) + " for " + Num(check.Cost) + ".");
        return check;
    }

    /// <summary>Recruit cost for roster size n after recruiting; n beyond the last band uses the last band (F5).</summary>
    public long RecruitCost(int n)
    {
        IReadOnlyList<CostBand> bands = _data.Economy.Recruit.CostBands;
        if (bands.Count == 0)
        {
            return 0;
        }

        foreach (CostBand band in bands)
        {
            if (n >= band.MinN && n <= band.MaxN)
            {
                return band.Cost;
            }
        }

        return n > bands[^1].MaxN ? bands[^1].Cost : bands[0].Cost;
    }

    /// <summary>Checks StartUpgrade without changing anything: busy, top grade, funds. Ok carries the cost.</summary>
    public TxResult CanStartUpgrade()
    {
        if (_save.Dorm.Upgrade is not null)
        {
            return Fail(ReasonKeys.DormBusy, 0);
        }

        DormGrade? next = NextGrade();
        if (next is null)
        {
            return Fail(ReasonKeys.DormMaxGrade, 0);
        }

        long cost = next.UpgradeCost ?? 0;
        return CanAfford(cost) ? new TxResult(true, null, cost) : Fail(ReasonKeys.InsufficientFunds, cost);
    }

    /// <summary>Starts the upgrade to the next grade (F6): one at a time, not at the top grade, cost deducted now.</summary>
    public TxResult StartUpgrade(long now)
    {
        _lastNow = now;
        TxResult check = CanStartUpgrade();
        if (!check.Ok)
        {
            return check;
        }

        DormGrade next = NextGrade()!;
        _save.Economy.Balance -= check.Cost;
        long duration = (next.UpgradeDurationMin ?? 0) * 60_000L;
        _save.Dorm.Upgrade = new DormUpgrade(next.Grade, now, duration);
        AppLog.Write(LogLevel.Info, LogCategory, "Dorm upgrade to grade " + Num(next.Grade) + " started.");
        return check;
    }

    /// <summary>
    /// Completes the upgrade when wall now &gt;= started + duration and returns the new grade (once); null otherwise. A start
    /// time in the future is clamped to now first (R6, F19), so the remaining time never exceeds the duration.
    /// </summary>
    public int? CheckUpgrade(long now)
    {
        _lastNow = now;
        DormUpgrade? upgrade = _save.Dorm.Upgrade;
        if (upgrade is null)
        {
            return null;
        }

        if (upgrade.StartedAtMs > now)
        {
            upgrade = upgrade with { StartedAtMs = Clocks.ClampFuture(upgrade.StartedAtMs, now) };
            _save.Dorm.Upgrade = upgrade;
        }

        if (Clocks.Elapsed(now, upgrade.StartedAtMs) < upgrade.DurationMs)
        {
            return null;
        }

        _save.Dorm.Grade = upgrade.ToGrade;
        _save.Dorm.Upgrade = null;
        AppLog.Write(LogLevel.Info, LogCategory, "Dorm upgraded to grade " + Num(upgrade.ToGrade) + ".");
        return upgrade.ToGrade;
    }

    /// <summary>Completion time of the running upgrade, or null.</summary>
    public long? UpgradeDoneAt()
    {
        DormUpgrade? upgrade = _save.Dorm.Upgrade;
        return upgrade is null ? null : upgrade.StartedAtMs + upgrade.DurationMs;
    }

    /// <summary>Checks PaySnack without changing anything (funds for economy.snack_cost). Ok carries the cost.</summary>
    public TxResult CanPaySnack()
    {
        long cost = _data.Economy.SnackCost;
        return CanAfford(cost) ? new TxResult(true, null, cost) : Fail(ReasonKeys.InsufficientFunds, cost);
    }

    /// <summary>Pays the basic snack cost (economy.snack_cost). Engine calls it only for an accepted snack.</summary>
    public TxResult PaySnack()
    {
        TxResult check = CanPaySnack();
        if (check.Ok)
        {
            _save.Economy.Balance -= check.Cost;
        }

        return check;
    }

    /// <summary>Checks Place without changing anything: known non-orphan item, slot type of its definition, index in range.</summary>
    public TxResult CanPlace(string iid, SlotRef slot)
    {
        ArgumentNullException.ThrowIfNull(iid);
        ArgumentNullException.ThrowIfNull(slot);
        SaveFurnitureItem? item = ItemOf(iid);
        FurnitureDef? def = item is null ? null : DefOf(item.DefId);
        if (def is null)
        {
            return Fail(ReasonKeys.InvalidTarget, 0);
        }

        if (!string.Equals(def.Slot, slot.SlotType, StringComparison.Ordinal) || slot.Index < 0 || slot.Index >= SlotCount(slot.SlotType))
        {
            return Fail(ReasonKeys.PlaceSlotMismatch, 0);
        }

        return new TxResult(true, null, 0);
    }

    /// <summary>Places a stored or placed item into a slot of its slot type (F7). Items already in that slot go to storage.</summary>
    public TxResult Place(string iid, SlotRef slot)
    {
        TxResult check = CanPlace(iid, slot);
        if (!check.Ok)
        {
            return check;
        }

        foreach (SaveFurnitureItem other in _save.Furniture.Where(f => f.Iid != iid && SameSlot(f.Placed, slot)))
        {
            other.Placed = null;
        }

        ItemOf(iid)!.Placed = slot;
        return check;
    }

    /// <summary>Checks Unplace without changing anything: known non-orphan item.</summary>
    public TxResult CanUnplace(string iid)
    {
        ArgumentNullException.ThrowIfNull(iid);
        SaveFurnitureItem? item = ItemOf(iid);
        return item is null || DefOf(item.DefId) is null ? Fail(ReasonKeys.InvalidTarget, 0) : new TxResult(true, null, 0);
    }

    /// <summary>Moves a placed item back to storage.</summary>
    public TxResult Unplace(string iid)
    {
        TxResult check = CanUnplace(iid);
        if (check.Ok)
        {
            ItemOf(iid)!.Placed = null;
        }

        return check;
    }

    /// <summary>Checks GiftFurniture without changing anything: bought (not default), in storage, no owner, not orphan.</summary>
    public TxResult CanGiftFurniture(string iid)
    {
        ArgumentNullException.ThrowIfNull(iid);
        SaveFurnitureItem? item = ItemOf(iid);
        FurnitureDef? def = item is null ? null : DefOf(item.DefId);
        if (item is null || def is null || item.IsDefault || item.Placed is not null || item.OwnerChar is not null)
        {
            return Fail(ReasonKeys.GiftNotAllowed, 0);
        }

        return new TxResult(true, null, 0);
    }

    /// <summary>
    /// Gifts a bought furniture in storage without an owner (SPEC F9-6): marks the owner and places it on a random empty slot of
    /// its slot type (rng), or keeps it in storage when none is free. Default, placed, owned and orphan items are refused.
    /// </summary>
    public TxResult GiftFurniture(string iid, string charId)
    {
        ArgumentNullException.ThrowIfNull(charId);
        TxResult check = CanGiftFurniture(iid);
        if (!check.Ok)
        {
            return check;
        }

        SaveFurnitureItem item = ItemOf(iid)!;
        FurnitureDef def = DefOf(item.DefId)!;
        item.OwnerChar = charId;
        var free = new List<int>();
        for (int i = 0; i < SlotCount(def.Slot); i++)
        {
            var candidate = new SlotRef(def.Slot, i);
            if (!_save.Furniture.Any(f => SameSlot(f.Placed, candidate)))
            {
                free.Add(i);
            }
        }

        if (free.Count > 0)
        {
            item.Placed = new SlotRef(def.Slot, free[_rng.Next(free.Count)]);
        }

        return check;
    }

    /// <summary>Stock of a snack item.</summary>
    public long ItemCount(string itemId)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        return _save.Items.TryGetValue(itemId, out long count) ? Math.Max(0, count) : 0;
    }

    /// <summary>Consumes one snack item (accepted snack gift). Fails with gift.not_allowed when out of stock.</summary>
    public TxResult ConsumeItem(string itemId)
    {
        if (ItemCount(itemId) < 1)
        {
            return Fail(ReasonKeys.GiftNotAllowed, 0);
        }

        _save.Items[itemId] -= 1;
        return new TxResult(true, null, 0);
    }

    /// <summary>True when balance &gt;= cost &gt;= 0.</summary>
    public bool CanAfford(long cost) => cost >= 0 && _save.Economy.Balance >= cost;

    /// <summary>Room comfort = min(sum of placed non-orphan furniture comfort, comfort_cap); storage excluded (F7).</summary>
    public int Comfort()
    {
        long sum = 0;
        foreach (SaveFurnitureItem item in _save.Furniture)
        {
            FurnitureDef? def = item.Placed is null ? null : DefOf(item.DefId);
            if (def is not null)
            {
                sum += Math.Max(0, def.Comfort);
            }
        }

        return (int)Math.Min(sum, _data.Furniture.ComfortCap);
    }

    /// <summary>Current dorm grade row (falls back to the first row when the saved grade is missing from the data).</summary>
    public DormGrade CurrentGrade() =>
        _data.Dorm.Grades.FirstOrDefault(g => g.Grade == _save.Dorm.Grade) ?? _data.Dorm.Grades[0];

    /// <summary>R14: true when defId is missing from furniture.json (kept in the save, hidden, no comfort).</summary>
    public static bool IsOrphanFurniture(string defId, GameData data)
    {
        ArgumentNullException.ThrowIfNull(defId);
        ArgumentNullException.ThrowIfNull(data);
        return !data.Furniture.Furniture.Any(f => f.Id == defId);
    }

    /// <summary>Adds default furniture (first run) when the save has none; returns the number added.</summary>
    public int EnsureDefaultFurniture()
    {
        if (_save.Furniture.Count > 0)
        {
            return 0;
        }

        foreach (DefaultFurniture placed in _data.Furniture.Defaults)
        {
            _save.Furniture.Add(new SaveFurnitureItem
            {
                Iid = NextFurnitureIid(),
                DefId = placed.DefId,
                Placed = placed.Placed,
                OwnerChar = null,
                IsDefault = true,
            });
        }

        return _data.Furniture.Defaults.Count;
    }

    private FurnitureDef? DefOf(string defId) => _data.Furniture.Furniture.FirstOrDefault(f => f.Id == defId);

    private SaveFurnitureItem? ItemOf(string iid) => _save.Furniture.FirstOrDefault(f => f.Iid == iid);

    private DormGrade? NextGrade() => _data.Dorm.Grades.FirstOrDefault(g => g.Grade == _save.Dorm.Grade + 1);

    private bool PickRequired(int n) => n <= _data.Economy.Recruit.PickUntilRosterSize;

    private int SlotCount(string slotType)
    {
        DormGrade grade = CurrentGrade();
        return slotType switch
        {
            FloorSlot => grade.FloorSlots,
            WallSlot => grade.WallSlots,
            _ => 0,
        };
    }

    private static bool SameSlot(SlotRef? a, SlotRef b) =>
        a is not null && a.Index == b.Index && string.Equals(a.SlotType, b.SlotType, StringComparison.Ordinal);

    private string NextFurnitureIid()
    {
        int max = 0;
        foreach (SaveFurnitureItem item in _save.Furniture)
        {
            if (item.Iid.Length > 1 && item.Iid[0] == 'f'
                && int.TryParse(item.Iid.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > max)
            {
                max = n;
            }
        }

        return "f" + (max + 1).ToString(CultureInfo.InvariantCulture);
    }

    private static TxResult Fail(string reasonKey, long cost) => new(false, reasonKey, cost);

    private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static void WarnSaturationOnce()
    {
        if (_saturationLogged)
        {
            return;
        }

        _saturationLogged = true;
        AppLog.Write(LogLevel.Warn, LogCategory, "Currency arithmetic saturated at long.MaxValue.");
    }
}
