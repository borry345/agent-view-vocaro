using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class EconomyTests
{
    private static (Economy Economy, Roster Roster, SaveModel Save) Make(long balance, int seed = 1, params string[] roster)
    {
        SaveModel save = Fx.Save(balance, roster);
        var r = new Roster(Fx.Data, save);
        return (new Economy(Fx.Data, save, r, new Random(seed)), r, save);
    }

    private static readonly Func<string, long, bool> AllReal = (_, _) => true;

    [Fact]
    public void CreditTokens_ConvertsAndKeepsRemainder()
    {
        (Economy economy, _, SaveModel save) = Make(0);

        long first = economy.CreditTokens(new[] { Fx.Delta("s", 1, 25_000) }, AllReal);
        Assert.Equal(2, first);
        Assert.Equal(5_000, save.Economy.TokenRemainder);

        long second = economy.CreditTokens(new[] { Fx.Delta("s", 2, 5_000) }, AllReal);
        Assert.Equal(1, second);
        Assert.Equal(3, save.Economy.Balance);
        Assert.Equal(0, save.Economy.TokenRemainder);
    }

    [Fact]
    public void CreditTokens_DropsDeltasFailingIsReal_TA2_3()
    {
        (Economy economy, _, SaveModel save) = Make(0);
        TokenDelta[] deltas = { Fx.Delta("null-session", 1, 50_000), Fx.Delta("real", 2, 20_000) };

        economy.CreditTokens(deltas, (sid, _) => sid == "real");

        Assert.Equal(2, save.Economy.Balance);
        Assert.Equal(0, save.Economy.TokenRemainder);
    }

    [Fact]
    public void CreditTokens_SameWeightedTotalSameIncrease_TA3_3()
    {
        (Economy a, _, SaveModel saveA) = Make(0);
        (Economy b, _, SaveModel saveB) = Make(0);

        // Total is already the weighted sum of the four usage keys (R2); a split into different deltas must not matter.
        a.CreditTokens(new[] { Fx.Delta("s", 1, 37_000) }, AllReal);
        b.CreditTokens(new[] { Fx.Delta("s", 1, 7_000), Fx.Delta("s", 2, 20_000), Fx.Delta("s", 3, 10_000) }, AllReal);

        Assert.Equal(saveA.Economy.Balance, saveB.Economy.Balance);
        Assert.Equal(saveA.Economy.TokenRemainder, saveB.Economy.TokenRemainder);
    }

    [Fact]
    public void CreditTokens_CreditsGivenDeltasOnce_NoReweighting_TA3_1()
    {
        (Economy economy, _, SaveModel save) = Make(0);

        // I2 already turned repeated message ids into one delta of the final usage; Economy must credit exactly that.
        economy.CreditTokens(new[] { Fx.Delta("s", 1, 10_000, msgId: "m1") }, AllReal);

        Assert.Equal(1, save.Economy.Balance);
    }

    [Fact]
    public void CreditTokens_SaturatesAtLongMax_LogsOnce_TA3_11()
    {
        using var logDir = new TempDirectory();
        AppLog.Init(logDir.Path, new FakeClock(Fx.T0, 0));
        string logFile = logDir.Combine(AppLog.FileName);

        (Economy economy, _, SaveModel save) = Make(long.MaxValue - 5);
        long credited = economy.CreditTokens(new[] { Fx.Delta("s", 1, 100_000) }, AllReal);

        Assert.Equal(10, credited);
        Assert.Equal(long.MaxValue, save.Economy.Balance);
        int afterFirst = SaturationLines(logFile);
        Assert.True(afterFirst <= 1, "At most one saturation warning per process.");

        (Economy second, _, SaveModel save2) = Make(long.MaxValue);
        second.CreditTokens(new[] { Fx.Delta("s", 1, 100_000) }, AllReal);

        Assert.Equal(long.MaxValue, save2.Economy.Balance);
        Assert.Equal(afterFirst, SaturationLines(logFile));
    }

    private static int SaturationLines(string path) =>
        File.Exists(path) ? File.ReadAllLines(path).Count(l => l.Contains("saturated", StringComparison.Ordinal)) : 0;

    [Fact]
    public void BuyTenTimesInOneTick_NeverNegative_TA3_4()
    {
        (Economy economy, _, SaveModel save) = Make(1_000);
        var results = new List<TxResult>();
        for (int i = 0; i < 10; i++)
        {
            results.Add(economy.BuyFurniture("plant"));
            results.Add(economy.BuyItem("negi"));
        }

        Assert.True(save.Economy.Balance >= 0);
        long spent = results.Where(r => r.Ok).Sum(r => r.Cost);
        Assert.Equal(1_000 - spent, save.Economy.Balance);
        Assert.Contains(results, r => !r.Ok && r.ReasonKey == "tx.insufficient_funds");
        Assert.Equal(results.Count(r => r.Ok && r.Cost == 250), save.Furniture.Count);
    }

    [Fact]
    public void BuyFurniture_GoesToStorage_DuplicatesAllowed()
    {
        (Economy economy, _, SaveModel save) = Make(10_000);

        Assert.True(economy.BuyFurniture("sofa").Ok);
        Assert.True(economy.BuyFurniture("sofa").Ok);

        Assert.Equal(2, save.Furniture.Count(f => f.DefId == "sofa" && f.Placed is null && !f.IsDefault));
        Assert.Equal(2, save.Furniture.Select(f => f.Iid).Distinct().Count());
        Assert.Equal(10_000 - 2_400, save.Economy.Balance);
    }

    [Fact]
    public void BuyItem_StacksWithoutLimit()
    {
        (Economy economy, _, SaveModel save) = Make(10_000);

        economy.BuyItem("baguette", 3);
        economy.BuyItem("baguette");

        Assert.Equal(4, save.Items["baguette"]);
        Assert.Equal(10_000 - (4 * 120), save.Economy.Balance);
    }

    [Fact]
    public void Recruit_ReasonKeys_TA5_1()
    {
        string[] all = Fx.Data.Characters.Characters.Select(c => c.Id).ToArray();
        (Economy full, _, _) = Make(100_000, 1, all);
        Assert.Equal("recruit.no_candidates", full.Recruit("kagamine_rin", Fx.T0).ReasonKey);

        (Economy capped, _, SaveModel cappedSave) = Make(100_000, 1, "hatsune_miku", "kagamine_rin");
        TxResult atCap = capped.Recruit("kagamine_len", Fx.T0);
        Assert.False(atCap.Ok);
        Assert.Equal("recruit.roster_full", atCap.ReasonKey);
        Assert.Equal(100_000, cappedSave.Economy.Balance);

        (Economy poor, _, SaveModel poorSave) = Make(1_499, 1, "hatsune_miku", "kagamine_rin");
        poorSave.Dorm.Grade = 2;
        TxResult noMoney = poor.Recruit("kagamine_len", Fx.T0);
        Assert.Equal("tx.insufficient_funds", noMoney.ReasonKey);
        Assert.Equal(1_500, noMoney.Cost);
        Assert.Equal(1_499, poorSave.Economy.Balance);
        Assert.Equal(2, poorSave.Roster.Count);
    }

    [Fact]
    public void Recruit_SecondMemberIsFree_PickRequiredUpToFive_TA5_2()
    {
        (Economy economy, Roster roster, SaveModel save) = Make(0);

        TxResult missing = economy.Recruit(null, Fx.T0);
        Assert.False(missing.Ok);
        Assert.Equal("recruit.pick_required", missing.ReasonKey);

        TxResult ok = economy.Recruit("kagamine_rin", Fx.T0 + 5);
        Assert.True(ok.Ok);
        Assert.Equal(0, ok.Cost);
        Assert.Equal("kagamine_rin", economy.LastRecruited);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, roster.Members().Select(m => m.CharId));
        Assert.Equal(2, save.Roster.Single(m => m.CharId == "kagamine_rin").JoinSeq);
        Assert.Equal(Fx.T0 + 5, save.Roster.Single(m => m.CharId == "kagamine_rin").JoinedAt);
    }

    [Fact]
    public void Recruit_FromSixthIgnoresPick_GachaNeverRepeats_TA5_2()
    {
        string[] five = { "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito" };
        int recruits = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            (Economy economy, Roster roster, SaveModel save) = Make(1_000_000, seed, five);
            save.Dorm.Grade = 5;
            for (int n = 6; n <= 10; n++)
            {
                var before = roster.Members().Select(m => m.CharId).ToHashSet();
                TxResult result = economy.Recruit("hatsune_miku", Fx.T0);
                Assert.True(result.Ok);
                Assert.Equal(4_000, result.Cost);
                Assert.DoesNotContain(economy.LastRecruited!, before);
                recruits++;
            }

            Assert.Equal(10, save.Roster.Select(m => m.CharId).Distinct().Count());
        }

        Assert.Equal(1_000, recruits);
    }

    [Fact]
    public void RecruitCost_FollowsBands()
    {
        (Economy economy, _, _) = Make(0);

        Assert.Equal(0, economy.RecruitCost(2));
        Assert.Equal(1_500, economy.RecruitCost(3));
        Assert.Equal(1_500, economy.RecruitCost(5));
        Assert.Equal(4_000, economy.RecruitCost(6));
        Assert.Equal(4_000, economy.RecruitCost(11));
    }

    [Fact]
    public void Upgrade_CompletesExactlyAtDuration_Once_TA6_1()
    {
        (Economy economy, _, SaveModel save) = Make(3_000);
        long duration = 120 * Fx.Min;

        Assert.True(economy.StartUpgrade(Fx.T0).Ok);
        Assert.Equal(0, save.Economy.Balance);
        Assert.Null(economy.CheckUpgrade(Fx.T0 + duration - 1));
        Assert.Equal(1, save.Dorm.Grade);
        Assert.Equal(2, economy.CheckUpgrade(Fx.T0 + duration));
        Assert.Equal(2, save.Dorm.Grade);
        Assert.Null(economy.CheckUpgrade(Fx.T0 + duration + 1));
    }

    [Fact]
    public void Upgrade_SecondStartIsBusy_BalanceUnchanged_TA6_2()
    {
        (Economy economy, _, SaveModel save) = Make(20_000);

        Assert.True(economy.StartUpgrade(Fx.T0).Ok);
        long balance = save.Economy.Balance;
        TxResult second = economy.StartUpgrade(Fx.T0 + 1);

        Assert.False(second.Ok);
        Assert.Equal("dorm.busy", second.ReasonKey);
        Assert.Equal(balance, save.Economy.Balance);
    }

    [Fact]
    public void Upgrade_AtTopGradeIsRefused()
    {
        (Economy economy, _, SaveModel save) = Make(1_000_000);
        save.Dorm.Grade = 5;

        Assert.Equal("dorm.max_grade", economy.StartUpgrade(Fx.T0).ReasonKey);
        Assert.Equal(1_000_000, save.Economy.Balance);
    }

    [Fact]
    public void Upgrade_FutureStartIsClampedToNow_TA19_3()
    {
        (Economy economy, _, SaveModel save) = Make(0);
        save.Dorm.Upgrade = new DormUpgrade(2, Fx.T0 + (10 * Fx.Hour), 2 * Fx.Hour);

        Assert.Null(economy.CheckUpgrade(Fx.T0));
        Assert.Equal(Fx.T0, save.Dorm.Upgrade!.StartedAtMs);
        Assert.Equal(2, economy.CheckUpgrade(Fx.T0 + (2 * Fx.Hour)));
    }

    [Fact]
    public void Place_FloorFurnitureOnWallSlot_IsRefused_TA7_1()
    {
        (Economy economy, _, SaveModel save) = Make(1_000);
        economy.BuyFurniture("plant");
        SaveFurnitureItem plant = save.Furniture.Single();

        TxResult result = economy.Place(plant.Iid, new SlotRef("wall", 0));

        Assert.False(result.Ok);
        Assert.Equal("place.slot_mismatch", result.ReasonKey);
        Assert.Null(plant.Placed);
    }

    [Fact]
    public void Place_OnOccupiedSlot_MovesOldToStorage_ComfortIsPlacedSumCapped_TA7_2()
    {
        (Economy economy, _, SaveModel save) = Make(100_000);
        economy.EnsureDefaultFurniture();
        Assert.Equal(15, economy.Comfort());

        economy.BuyFurniture("sofa");
        SaveFurnitureItem sofa = save.Furniture.Single(f => f.DefId == "sofa");
        SaveFurnitureItem desk = save.Furniture.Single(f => f.DefId == "desk_basic");
        Assert.True(economy.Place(sofa.Iid, desk.Placed!).Ok);

        Assert.Null(desk.Placed);
        Assert.Equal(new SlotRef("floor", 0), sofa.Placed);
        Assert.Equal(25, economy.Comfort());

        for (int i = 0; i < 12; i++)
        {
            economy.BuyFurniture("sofa");
        }

        int index = 0;
        foreach (SaveFurnitureItem item in save.Furniture.Where(f => f.Placed is null && f.DefId == "sofa").Take(3))
        {
            index++;
            economy.Place(item.Iid, new SlotRef("floor", index));
        }

        save.Dorm.Grade = 5;
        foreach (SaveFurnitureItem item in save.Furniture.Where(f => f.Placed is null && f.DefId == "sofa").Take(4))
        {
            index++;
            economy.Place(item.Iid, new SlotRef("floor", index));
        }

        Assert.Equal(100, economy.Comfort());
    }

    [Fact]
    public void OrphanFurniture_StaysInSave_NoComfort_TA7_3()
    {
        (Economy economy, _, SaveModel save) = Make(0);
        save.Furniture.Add(new SaveFurnitureItem { Iid = "f9", DefId = "gone_table", Placed = new SlotRef("floor", 1) });
        save.Furniture.Add(new SaveFurnitureItem { Iid = "f10", DefId = "sofa", Placed = new SlotRef("floor", 2) });

        Assert.True(Economy.IsOrphanFurniture("gone_table", Fx.Data));
        Assert.False(Economy.IsOrphanFurniture("sofa", Fx.Data));
        Assert.Equal(15, economy.Comfort());
        Assert.Contains(save.Furniture, f => f.DefId == "gone_table");
        Assert.False(economy.Place("f9", new SlotRef("floor", 0)).Ok);
    }

    [Fact]
    public void GiftFurniture_SetsOwner_PlacesOnFreeSlot_RefusesDefaultAndOwned()
    {
        (Economy economy, _, SaveModel save) = Make(10_000);
        economy.EnsureDefaultFurniture();
        economy.BuyFurniture("poster");
        SaveFurnitureItem poster = save.Furniture.Single(f => f.DefId == "poster");

        Assert.True(economy.GiftFurniture(poster.Iid, "hatsune_miku").Ok);
        Assert.Equal("hatsune_miku", poster.OwnerChar);
        Assert.Equal("wall", poster.Placed!.SlotType);
        Assert.InRange(poster.Placed.Index, 0, 1);

        Assert.Equal("gift.not_allowed", economy.GiftFurniture(poster.Iid, "hatsune_miku").ReasonKey);
        SaveFurnitureItem desk = save.Furniture.Single(f => f.DefId == "desk_basic");
        Assert.Equal("gift.not_allowed", economy.GiftFurniture(desk.Iid, "hatsune_miku").ReasonKey);
    }

    [Fact]
    public void GiftFurniture_NoFreeSlot_StaysInStorageWithOwner()
    {
        (Economy economy, _, SaveModel save) = Make(10_000);
        for (int i = 0; i < 3; i++)
        {
            economy.BuyFurniture("poster");
        }

        List<SaveFurnitureItem> posters = save.Furniture.ToList();
        economy.Place(posters[0].Iid, new SlotRef("wall", 0));
        economy.Place(posters[1].Iid, new SlotRef("wall", 1));

        Assert.True(economy.GiftFurniture(posters[2].Iid, "hatsune_miku").Ok);
        Assert.Equal("hatsune_miku", posters[2].OwnerChar);
        Assert.Null(posters[2].Placed);
    }

    [Fact]
    public void Unplace_ReturnsToStorage()
    {
        (Economy economy, _, SaveModel save) = Make(0);
        economy.EnsureDefaultFurniture();
        SaveFurnitureItem bed = save.Furniture.Single(f => f.DefId == "bed_basic");

        Assert.True(economy.Unplace(bed.Iid).Ok);
        Assert.Null(bed.Placed);
        Assert.Equal(5, economy.Comfort());
    }

    [Fact]
    public void PaySnack_DeductsSnackCost_RefusesWhenShort()
    {
        (Economy economy, _, SaveModel save) = Make(60);

        Assert.True(economy.PaySnack().Ok);
        Assert.Equal(10, save.Economy.Balance);
        Assert.Equal("tx.insufficient_funds", economy.PaySnack().ReasonKey);
        Assert.Equal(10, save.Economy.Balance);
    }

    [Fact]
    public void Recruit_IgnoresTheDormLimit_WhenTheDormIsOff()
    {
        SaveModel save = Fx.Save(1_000_000, "hatsune_miku", "kagamine_rin");
        var economy = new Economy(Fx.Data, save, new Roster(Fx.Data, save), new Random(1), capByDorm: false);

        Assert.True(economy.CanRecruit("kagamine_len").Ok);
    }
}
