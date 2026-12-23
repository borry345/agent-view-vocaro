using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G3 tester, F7 decorating. Numbers from furniture.json (comfort_cap 100; desk_basic 300/5, bed_basic 400/10, sofa 1200/15,
/// plant 250/5 floor, poster 200/3 wall, shelf 450/5 wall, clock 350/4 wall; defaults desk floor 0 and bed floor 3),
/// items.json (baguette 120, karaage 150, negi 80) and dorm.json grade 1 (floor 4 slots, wall 2 slots).
/// </summary>
public sealed class F7_DecorTests
{
    private static SlotRef Floor(int i) => new("floor", i);

    private static SlotRef Wall(int i) => new("wall", i);

    private static G3Rig FirstRun(long balance = 0)
    {
        SaveModel save = Fx.Save(balance);
        var g = new G3Rig(save);
        g.Save.Furniture.Clear();
        g.E.State.Economy.EnsureDefaultFurniture();
        return g;
    }

    private static string IidOf(G3Rig g, string defId) => g.Save.Furniture.Last(f => f.DefId == defId).Iid;

    [Fact]
    public void FirstRun_RoomHasBedAndDeskPlaced()
    {
        var save = new SaveModel();
        using var g = new G3Rig(save);

        g.E.CompleteOnboarding(g.Wall);

        List<FurnitureView> furniture = g.Snap.Furniture!.ToList();
        Assert.Equal(2, furniture.Count);
        FurnitureView desk = furniture.Single(f => f.DefId == "desk_basic");
        FurnitureView bed = furniture.Single(f => f.DefId == "bed_basic");
        Assert.Equal(Floor(0), desk.Placed);
        Assert.Equal(Floor(3), bed.Placed);
        Assert.All(furniture, f => Assert.True(f.IsDefault));
    }

    [Fact]
    public void Buy_DeductsPrice_ChroniclesPurchase_GoesToStorage()
    {
        using G3Rig g = FirstRun(1_200);

        TxResult p = g.Preview(CommandKinds.BuyFurniture, target: "sofa");
        TxResult r = g.Do(CommandKinds.BuyFurniture, target: "sofa");

        Assert.True(p.Ok);
        Assert.Equal(1_200, p.Cost);
        Assert.True(r.Ok);
        Assert.Equal(0, g.Save.Economy.Balance);
        FurnitureView sofa = g.Snap.Furniture!.Single(f => f.DefId == "sofa");
        Assert.Null(sofa.Placed);
        Assert.False(sofa.IsDefault);
        Assert.Null(sofa.OwnerChar);
        Assert.Contains("furniture_buy", g.ChronicleTypes());
    }

    [Fact]
    public void Buy_OneShort_Refused_NoChangeNoChronicle()
    {
        using G3Rig g = FirstRun(1_199);

        TxResult r = g.Do(CommandKinds.BuyFurniture, target: "sofa");

        Assert.False(r.Ok);
        Assert.Equal("tx.insufficient_funds", r.ReasonKey);
        Assert.Equal(1_199, g.Save.Economy.Balance);
        Assert.Equal(2, g.Snap.Furniture!.Count);
        Assert.DoesNotContain("furniture_buy", g.ChronicleTypes());
    }

    [Fact]
    public void Buy_SameKindTwice_Allowed_TwoInstances_EvenWhenOwnedDefault()
    {
        using G3Rig g = FirstRun(2_000);

        Assert.True(g.Do(CommandKinds.BuyFurniture, target: "desk_basic").Ok);
        Assert.True(g.Do(CommandKinds.BuyFurniture, target: "desk_basic").Ok);

        List<FurnitureView> desks = g.Snap.Furniture!.Where(f => f.DefId == "desk_basic").ToList();
        Assert.Equal(3, desks.Count);
        Assert.Equal(3, desks.Select(d => d.Iid).Distinct().Count());
        Assert.Equal(1_400, g.Save.Economy.Balance);
    }

    [Fact]
    public void Shop_OnlyFurnitureAndSnackItems_NoOtherPurchaseKind()
    {
        var buyKinds = typeof(CommandKinds).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.Name.StartsWith("Buy", StringComparison.Ordinal)).Select(f => f.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "BuyFurniture", "BuyItem" }, buyKinds);
        // items.json lists snack items only (ids baguette / karaage / negi); every furniture kind is a furniture row.
        Assert.Equal(new[] { "baguette", "karaage", "negi" }, Fx.Data.Items.Items.Select(i => i.Id).ToArray());
        using G3Rig g = FirstRun(1_000_000);
        Assert.Equal("tx.invalid_target", g.Do(CommandKinds.BuyItem, target: "sofa").ReasonKey);
        Assert.Equal("tx.invalid_target", g.Do(CommandKinds.BuyFurniture, target: "baguette").ReasonKey);
        Assert.Equal("command.unknown", g.Do("buy_skin", "hatsune_miku", "default").ReasonKey);
    }

    [Fact]
    public void BuyItem_StacksQuantity_NoHoldingLimit()
    {
        using G3Rig g = FirstRun(1_000_000);

        Assert.True(g.Do(CommandKinds.BuyItem, target: "baguette").Ok);
        Assert.True(g.Do(CommandKinds.BuyItem, target: "baguette", qty: 2).Ok);
        Assert.Equal(3, g.Snap.Items!["baguette"]);
        Assert.True(g.Do(CommandKinds.BuyItem, target: "baguette", qty: 5_000).Ok);

        Assert.Equal(5_003, g.Snap.Items!["baguette"]);
        Assert.Equal(1_000_000 - (120 * 5_003), g.Save.Economy.Balance);
        Assert.True(g.Do(CommandKinds.BuyItem, target: "negi", qty: 1).Ok);
        Assert.Equal(1, g.Snap.Items!["negi"]);
        Assert.Equal("tx.invalid_target", g.Do(CommandKinds.BuyItem, target: "negi", qty: 0).ReasonKey);
    }

    [Fact]
    public void BuyItem_Insufficient_NoChange()
    {
        using G3Rig g = FirstRun(239);

        TxResult r = g.Do(CommandKinds.BuyItem, target: "baguette", qty: 2); // 240

        Assert.False(r.Ok);
        Assert.Equal(239, g.Save.Economy.Balance);
        Assert.False(g.Snap.Items!.ContainsKey("baguette"));
    }

    [Fact]
    public void Place_BoughtFloorAndWallFurniture_ShownInSlot_UnplaceReturnsToStorage()
    {
        using G3Rig g = FirstRun(10_000);
        g.Do(CommandKinds.BuyFurniture, target: "plant");
        g.Do(CommandKinds.BuyFurniture, target: "poster");
        string plant = IidOf(g, "plant");
        string poster = IidOf(g, "poster");

        Assert.True(g.Do(CommandKinds.Place, target: plant, slot: Floor(1)).Ok);
        Assert.True(g.Do(CommandKinds.Place, target: poster, slot: Wall(0)).Ok);
        Assert.Equal(Floor(1), g.Snap.Furniture!.Single(f => f.Iid == plant).Placed);
        Assert.Equal(Wall(0), g.Snap.Furniture!.Single(f => f.Iid == poster).Placed);

        Assert.True(g.Do(CommandKinds.Unplace, target: plant).Ok);
        Assert.Null(g.Snap.Furniture!.Single(f => f.Iid == plant).Placed);
        // A stored piece can be placed again.
        Assert.True(g.Do(CommandKinds.Place, target: plant, slot: Floor(2)).Ok);
        Assert.Equal(Floor(2), g.Snap.Furniture!.Single(f => f.Iid == plant).Placed);
    }

    [Fact]
    public void Place_WrongSlotTypeEitherWay_Refused_NothingMoves()
    {
        using G3Rig g = FirstRun(10_000);
        g.Do(CommandKinds.BuyFurniture, target: "plant");
        g.Do(CommandKinds.BuyFurniture, target: "poster");
        string plant = IidOf(g, "plant");
        string poster = IidOf(g, "poster");

        TxResult floorOnWall = g.Do(CommandKinds.Place, target: plant, slot: Wall(0));
        TxResult wallOnFloor = g.Do(CommandKinds.Place, target: poster, slot: Floor(1));

        Assert.False(floorOnWall.Ok);
        Assert.Equal("place.slot_mismatch", floorOnWall.ReasonKey);
        Assert.False(wallOnFloor.Ok);
        Assert.Equal("place.slot_mismatch", wallOnFloor.ReasonKey);
        Assert.Null(g.Snap.Furniture!.Single(f => f.Iid == plant).Placed);
        Assert.Null(g.Snap.Furniture!.Single(f => f.Iid == poster).Placed);
    }

    [Fact]
    public void Place_MoreThanSlotCount_Impossible_IndexBoundaryAndOccupancyCap()
    {
        using G3Rig g = FirstRun(100_000);
        for (int i = 0; i < 6; i++)
        {
            g.Do(CommandKinds.BuyFurniture, target: "plant");
        }

        // Grade 1: floor slots 0..3 (4 slots), wall slots 0..1 (2 slots). Index 4 / -1 are out of range.
        string spare = IidOf(g, "plant");
        Assert.Equal("place.slot_mismatch", g.Do(CommandKinds.Place, target: spare, slot: Floor(4)).ReasonKey);
        Assert.Equal("place.slot_mismatch", g.Do(CommandKinds.Place, target: spare, slot: Floor(-1)).ReasonKey);
        g.Do(CommandKinds.BuyFurniture, target: "poster");
        Assert.Equal("place.slot_mismatch", g.Do(CommandKinds.Place, target: IidOf(g, "poster"), slot: Wall(2)).ReasonKey);

        // Six plants over four floor slots (round robin): later ones replace earlier ones, never more than 4 stand at once.
        List<string> plants = g.Save.Furniture.Where(f => f.DefId == "plant").Select(f => f.Iid).ToList();
        for (int i = 0; i < plants.Count; i++)
        {
            Assert.True(g.Do(CommandKinds.Place, target: plants[i], slot: Floor(i % 4)).Ok);
            Assert.True(g.Snap.Furniture!.Count(f => f.Placed is { SlotType: "floor" }) <= 4);
        }

        int placedFloor = g.Snap.Furniture!.Count(f => f.Placed is { SlotType: "floor" });
        Assert.Equal(4, placedFloor);
        Assert.Equal(4, g.Snap.Furniture!.Where(f => f.Placed is not null).Select(f => f.Placed!.Index).Distinct().Count());
    }

    [Fact]
    public void Place_OnOccupiedSlot_OldPieceGoesToStorage_NewPieceSits()
    {
        using G3Rig g = FirstRun(10_000);
        g.Do(CommandKinds.BuyFurniture, target: "sofa");
        string sofa = IidOf(g, "sofa");
        string desk = g.Save.Furniture.Single(f => f.DefId == "desk_basic").Iid;

        TxResult r = g.Do(CommandKinds.Place, target: sofa, slot: Floor(0)); // the default desk sits at floor 0

        Assert.True(r.Ok);
        Assert.Equal(Floor(0), g.Snap.Furniture!.Single(f => f.Iid == sofa).Placed);
        Assert.Null(g.Snap.Furniture!.Single(f => f.Iid == desk).Placed);
        Assert.Contains(g.Snap.Furniture!, f => f.Iid == desk); // kept in storage, not deleted or sold
        Assert.Equal(10_000 - 1_200, g.Save.Economy.Balance); // no refund
    }

    [Fact]
    public void NoResale_NoSellCommandAndNoBalanceReturn()
    {
        using G3Rig g = FirstRun(1_000);
        g.Do(CommandKinds.BuyFurniture, target: "plant");
        string plant = IidOf(g, "plant");
        long after = g.Save.Economy.Balance;

        Assert.DoesNotContain(typeof(CommandKinds).GetFields(BindingFlags.Public | BindingFlags.Static),
                              f => f.Name.Contains("Sell", StringComparison.OrdinalIgnoreCase) || f.Name.Contains("Resale", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("command.unknown", g.Do("sell", target: plant).ReasonKey);
        Assert.Equal("command.unknown", g.Do("sell_furniture", target: plant).ReasonKey);
        Assert.Equal(after, g.Save.Economy.Balance);
        Assert.Contains(g.Snap.Furniture!, f => f.Iid == plant);
    }

    [Fact]
    public void Comfort_SumOfPlacedOnly_StorageExcluded_CapApplies()
    {
        using G3Rig g = FirstRun(100_000);
        Assert.Equal(15, g.Snap.Comfort); // desk 5 + bed 10
        g.Do(CommandKinds.BuyFurniture, target: "sofa");
        Assert.Equal(15, g.Snap.Comfort); // stored sofa does not count
        string sofa = IidOf(g, "sofa");
        g.Do(CommandKinds.Place, target: sofa, slot: Floor(1));
        Assert.Equal(30, g.Snap.Comfort);
        g.Do(CommandKinds.Unplace, target: sofa);
        Assert.Equal(15, g.Snap.Comfort);

        // Cap: 8 more placed sofas (15 each) plus the 15 base exceed 100, so comfort is min(sum, comfort_cap).
        for (int i = 0; i < 8; i++)
        {
            g.Save.Furniture.Add(G3.Item("x" + i, "sofa", Floor(100 + i)));
        }

        Assert.Equal(100, g.Snap.Comfort);
    }

    [Fact]
    public void OrphanFurniture_StaysInSave_HiddenFromSnapshot_NoComfort_NewPurchaseBlocked()
    {
        SaveModel save = Fx.Save(10_000);
        save.Furniture.Add(G3.Item("f1", "ghost_table", Floor(0)));
        save.Furniture.Add(G3.Item("f2", "sofa", Floor(1)));
        using var g = new G3Rig(save);

        Assert.Equal(new[] { "f2" }, g.Snap.Furniture!.Select(f => f.Iid).ToArray());
        Assert.Contains(g.Save.Furniture, f => f.Iid == "f1");
        Assert.Equal(15, g.Snap.Comfort); // sofa only
        TxResult buy = g.Do(CommandKinds.BuyFurniture, target: "ghost_table");
        Assert.False(buy.Ok);
        Assert.Equal("tx.invalid_target", buy.ReasonKey);
        Assert.Equal(10_000, g.Save.Economy.Balance);
        Assert.Equal("tx.invalid_target", g.Do(CommandKinds.Place, target: "f1", slot: Floor(2)).ReasonKey);
    }

    [Fact]
    public void FurnitureRow_HasNameKindSlotPricePoseAndComfort_AllResolvable()
    {
        Assert.NotEmpty(Fx.Data.Furniture.Furniture);
        foreach (FurnitureDef f in Fx.Data.Furniture.Furniture)
        {
            Assert.True(Fx.Data.Strings.Strings.ContainsKey(f.NameKey), f.Id + " name_key");
            Assert.False(string.IsNullOrEmpty(f.Kind), f.Id + " kind");
            Assert.Contains(f.Slot, new[] { "floor", "wall" });
            Assert.True(f.Price > 0, f.Id + " price");
            Assert.True(f.Comfort >= 0, f.Id + " comfort");
            // Interaction pose: functional furniture must name a pose that poses.json can resolve (required or fallback key).
            if (f.Use != "none")
            {
                Assert.NotNull(f.Pose);
                Assert.True(Fx.Data.Poses.Required.Contains(f.Pose!) || Fx.Data.Poses.Fallback.ContainsKey(f.Pose!), f.Id + " pose " + f.Pose);
            }
        }
    }

    [Fact]
    public void NoFloorFurniture_RestingCharacterWalks_WorkingOnesSitOnFloor()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin"); // Fx.Save leaves the room empty
        using var g = new G3Rig(save);
        g.Open("A");

        BandModel snap = g.Snap;
        IReadOnlyList<BodyPlacement> bodies = BodyLayout.PlaceBodies(snap, g.E.State.Economy.CurrentGrade(), snap.SortKey,
                                                                     Fx.Data.Furniture.Furniture, Fx.Data.Poses);

        BodyPlacement working = bodies.Single(b => b.OverflowCount == 0 && b.CharId == "hatsune_miku");
        BodyPlacement resting = bodies.Single(b => b.OverflowCount == 0 && b.CharId == "kagamine_rin");
        Assert.Equal("floor_sit", working.PoseKey);
        Assert.Equal("walk", resting.PoseKey);
    }

    [Fact]
    public void WithDefaultFurniture_WorkingUsesDeskPose_RestingUsesBedPose()
    {
        using G3Rig g = FirstRun(0);
        g.Save.Roster.Add(new SaveRosterMember { CharId = "kagamine_rin", JoinSeq = 2, JoinedAt = Fx.T0, SkinId = "default" });
        g.Open("A");
        BandModel snap = g.Snap;

        IReadOnlyList<BodyPlacement> bodies = BodyLayout.PlaceBodies(snap, g.E.State.Economy.CurrentGrade(), snap.SortKey,
                                                                     Fx.Data.Furniture.Furniture, Fx.Data.Poses);

        Assert.Equal("work", bodies.Single(b => b.OverflowCount == 0 && b.CharId == "hatsune_miku").PoseKey);
        Assert.Equal("sleep", bodies.Single(b => b.OverflowCount == 0 && b.CharId == "kagamine_rin").PoseKey);
    }
}
