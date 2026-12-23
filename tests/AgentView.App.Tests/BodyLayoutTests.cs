using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>R17 body placement (TA13-1, TA13-2) through the pure Core.Layout.BodyLayout.</summary>
public sealed class BodyLayoutTests
{
    private static IReadOnlyList<BodyPlacement> Place(BandModel model, int grade = 1) =>
        BodyLayout.PlaceBodies(model, Grade(grade), model.SortKey, Defaults.Furniture.Furniture, Defaults.Poses);

    private static BodyPlacement Of(IReadOnlyList<BodyPlacement> result, string? charId, string? aid = null) =>
        result.Single(p => p.OverflowCount == 0 && p.CharId == charId && p.Aid == aid);

    [Fact]
    public void TA13_1_FavoriteMainWorking_TakesZone1AtTheDesk()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2) }, new[] { S("s1", UnitState.Working) }, new[] { A("s1", "hatsune_miku") },
                                favorites: new[] { "hatsune_miku" });

        IReadOnlyList<BodyPlacement> result = Place(model);

        BodyPlacement miku = Of(result, "hatsune_miku");
        Assert.Same(miku, result[0]);
        Assert.Equal(1, miku.Zone);
        Assert.Equal("work", miku.PoseKey);
    }

    [Fact]
    public void TA13_1_FavoriteMainBored_GoesToRestFurnitureNotZone1()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1) }, new[] { S("s1", UnitState.Bored) }, new[] { A("s1", "hatsune_miku") },
                                favorites: new[] { "hatsune_miku" });

        BodyPlacement miku = Of(Place(model), "hatsune_miku");

        Assert.Equal(4, miku.Zone);
        Assert.Equal("rest", miku.PoseKey);
    }

    [Fact]
    public void TA13_1_UnassignedBody_GoesToRestFurnitureNotZone1()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2) }, new[] { S("s1", UnitState.Working) }, new[] { A("s1", "hatsune_miku") },
                                favorites: new[] { "kagamine_rin" });

        IReadOnlyList<BodyPlacement> result = Place(model);

        BodyPlacement rin = Of(result, "kagamine_rin");
        Assert.Equal(4, rin.Zone);
        Assert.Null(rin.State);
        Assert.Equal("sleep", rin.PoseKey);
        Assert.Equal(1, Of(result, "hatsune_miku").Zone);
    }

    [Fact]
    public void TA13_1_NoDeskInZone1_FavoriteWorksSittingOnTheFloor()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1) }, new[] { S("s1", UnitState.Working) }, new[] { A("s1", "hatsune_miku") },
                                favorites: new[] { "hatsune_miku" }, furniture: new[] { F("i2", "bed_basic", 3) });

        BodyPlacement miku = Of(Place(model), "hatsune_miku");

        Assert.Equal(1, miku.Zone);
        Assert.Equal("floor_sit", miku.PoseKey);
    }

    [Fact]
    public void FavoriteMainHumming_TakesZone1WithTheHumPose()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1) }, new[] { S("s1", UnitState.Humming) }, new[] { A("s1", "hatsune_miku") },
                                favorites: new[] { "hatsune_miku" });

        BodyPlacement miku = Of(Place(model), "hatsune_miku");

        Assert.Equal(1, miku.Zone);
        Assert.Equal("hum", miku.PoseKey);
    }

    [Theory]
    [InlineData(UnitState.Asking)]
    [InlineData(UnitState.Permission)]
    public void WaitingStates_StandAtTheDoorEvenForTheFavorite(UnitState state)
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1) }, new[] { S("s1", state) }, new[] { A("s1", "hatsune_miku") }, favorites: new[] { "hatsune_miku" });

        BodyPlacement miku = Of(Place(model), "hatsune_miku");

        Assert.Equal(BodyLayout.DoorZone(Grade()), miku.Zone);
        Assert.Equal(5, miku.Zone);
        Assert.Equal("wait", miku.PoseKey);
    }

    [Fact]
    public void SlotIsOnlyForTheMostRecentFavorite_UnderJoinOrder()
    {
        // rin is the most recent favorite but bored; miku is an older favorite and does not get the slot.
        BandModel model = Model(new[] { R("megurine_luka", 1), R("hatsune_miku", 2), R("kagamine_rin", 3) },
                                new[] { S("s1", UnitState.Working), S("s2", UnitState.Working), S("s3", UnitState.Bored) },
                                new[] { A("s1", "megurine_luka"), A("s2", "hatsune_miku"), A("s3", "kagamine_rin") },
                                favorites: new[] { "kagamine_rin", "hatsune_miku" }, sortKey: BodyLayout.SortJoinOrder);

        IReadOnlyList<BodyPlacement> result = Place(model);

        Assert.Equal(new[] { "megurine_luka", "hatsune_miku", "kagamine_rin" }, result.Select(p => p.CharId).ToArray());
        Assert.Equal(1, Of(result, "megurine_luka").Zone);
        Assert.Equal("floor_sit", Of(result, "hatsune_miku").PoseKey);
        Assert.Equal(4, Of(result, "kagamine_rin").Zone);
    }

    [Fact]
    public void JoinOrderSort_KeepsTheFavoriteSlotFirst()
    {
        BandModel model = Model(new[] { R("megurine_luka", 1), R("hatsune_miku", 2) },
                                new[] { S("s1", UnitState.Working), S("s2", UnitState.Working) },
                                new[] { A("s1", "megurine_luka"), A("s2", "hatsune_miku") },
                                favorites: new[] { "hatsune_miku" }, sortKey: BodyLayout.SortJoinOrder);

        IReadOnlyList<BodyPlacement> result = Place(model);

        Assert.Equal("hatsune_miku", result[0].CharId);
        Assert.Equal(1, result[0].Zone);
        Assert.Equal("work", result[0].PoseKey);
        Assert.Equal("floor_sit", Of(result, "megurine_luka").PoseKey);
        Assert.NotEqual(1, Of(result, "megurine_luka").Zone);
    }

    [Fact]
    public void TA13_2_Overflow_CutsFromTheEndAndAppendsOnePlusNEntry_NullBodiesAfterReal()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2), R("kagamine_len", 3) },
                                new[] { S("n1", UnitState.Asking), S("n2", UnitState.Working) },
                                new[] { A("n1", null, 10), A("n2", null, 20) });

        IReadOnlyList<BodyPlacement> result = Place(model);

        Assert.Equal(5, result.Count);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin", "kagamine_len", null }, result.Take(4).Select(p => p.CharId).ToArray());
        Assert.Equal("n1", result[3].Sid);
        Assert.All(result.Take(4), p => Assert.Equal(0, p.OverflowCount));
        Assert.Equal(1, result[4].OverflowCount);
        Assert.Equal(BodyLayout.OverflowZone, result[4].Zone);
        Assert.Single(result, p => p.OverflowCount > 0);
    }

    [Fact]
    public void NoOverflowEntry_WhenBodiesFit()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2) });

        Assert.DoesNotContain(Place(model), p => p.OverflowCount > 0);
    }

    [Fact]
    public void DisplayOrder_FollowsTheFiveGroups()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2), R("kagamine_len", 3) },
                                new[] { S("s1", UnitState.Working, null, ("a1", 2, UnitState.Working)), S("n1", UnitState.Working, null, ("b1", 2, UnitState.Asking)) },
                                new[] { A("s1", "hatsune_miku"), A("n1", null, 5) });

        IReadOnlyList<BodyPlacement> result = Place(model, grade: 5);

        Assert.Equal(
            new (string?, string?, string?)[] { ("hatsune_miku", "s1", null), ("hatsune_miku", "s1", "a1"), ("kagamine_rin", null, null), ("kagamine_len", null, null), (null, "n1", null), (null, "n1", "b1") },
            result.Select(p => (p.CharId, p.Sid, p.Aid)).ToArray());
        Assert.Equal(2, Of(result, "hatsune_miku", "a1").UnitNumber);
        Assert.Equal(BodyLayout.DoorZone(Grade(5)), result[5].Zone);
    }

    [Fact]
    public void NullCharacterWithoutSessions_ShowsNoSilhouette()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1) });

        Assert.DoesNotContain(Place(model), p => p.CharId is null);
    }

    [Fact]
    public void FavoriteAffectionSort_OrdersByStageDescendingThenJoinOrder()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2), R("kagamine_len", 3), R("megurine_luka", 4) },
                                characters: new[] { C("hatsune_miku", "Miku", 1), C("kagamine_rin", "Rin", 3), C("kagamine_len", "Len", 2), C("megurine_luka", "Luka", 3) },
                                grade: 2);

        Assert.Equal(new[] { "kagamine_rin", "megurine_luka", "kagamine_len", "hatsune_miku" }, Place(model, 2).Select(p => p.CharId).ToArray());
    }

    [Fact]
    public void NameSort_UsesUnicodeCodePointOrderNotUtf16Units()
    {
        // U+FF21 sorts before U+20000 by code point; UTF-16 ordinal order would put the surrogate pair (0xD840) first.
        BandModel model = Model(new[] { R("kagamine_rin", 1), R("hatsune_miku", 2) }, sortKey: BodyLayout.SortName,
                                characters: new[] { C("kagamine_rin", "\U00020000"), C("hatsune_miku", "Ａ") });

        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, Place(model).Select(p => p.CharId).ToArray());
    }

    [Fact]
    public void UnknownSortKey_FallsBackToFavoriteAffection()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2) }, favorites: new[] { "kagamine_rin" }, sortKey: "nonsense");

        Assert.Equal(new[] { "kagamine_rin", "hatsune_miku" }, Place(model).Select(p => p.CharId).ToArray());
    }

    [Fact]
    public void SameInput_GivesTheSameOutput()
    {
        BandModel model = Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2), R("kagamine_len", 3) },
                                new[] { S("s1", UnitState.Working), S("n1", UnitState.Bored) },
                                new[] { A("s1", "kagamine_rin"), A("n1", null, 3) }, favorites: new[] { "kagamine_rin" });

        Assert.Equal(Place(model), Place(model));
    }
}
