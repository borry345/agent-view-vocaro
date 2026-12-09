using System;
using System.Collections.Generic;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class CharacterSimTests
{
    private static readonly IReadOnlyList<UnitStateView> NoUnits = Array.Empty<UnitStateView>();

    private static (CharacterSim Sim, SaveModel Save) Make(GameData? data = null, params string[] roster)
    {
        SaveModel save = Fx.Save(0, roster);
        return (new CharacterSim(data ?? Fx.Data, save), save);
    }

    private static UnitStateView MainUnit(string charId, UnitState state) => new("s-" + charId, null, 1, state, 0, charId);

    private static UnitStateView Sub(string charId, UnitState state) => new("s-" + charId, "a1", 2, state, 0, charId);

    [Fact]
    public void MoodBandOf_BoundariesBelongUpward_TA8_1()
    {
        MoodBands bands = Fx.Data.Mood.Bands;

        Assert.Equal(MoodBand.Low, CharacterSim.MoodBandOf(32, bands));
        Assert.Equal(MoodBand.Mid, CharacterSim.MoodBandOf(33, bands));
        Assert.Equal(MoodBand.Mid, CharacterSim.MoodBandOf(66, bands));
        Assert.Equal(MoodBand.High, CharacterSim.MoodBandOf(67, bands));
    }

    [Fact]
    public void Comfort_RiseRatio15_FallRatioInverse_TA8_2()
    {
        double Rise(int comfort)
        {
            (CharacterSim sim, SaveModel save) = Make();
            sim.SimTick(Fx.Hour, new[] { MainUnit("miku", UnitState.Working) }, comfort);
            return save.Characters["miku"].Mood - 50;
        }

        double Fall(int comfort)
        {
            (CharacterSim sim, SaveModel save) = Make();
            sim.SimTick(Fx.Hour, NoUnits, comfort);
            return 50 - save.Characters["miku"].Mood;
        }

        Assert.Equal(1.5, Rise(100) / Rise(0), 9);
        Assert.Equal(1 / 1.5, Fall(100) / Fall(0), 9);
        Assert.Equal(12, Rise(0), 9);
        Assert.Equal(6, Fall(0), 9);
    }

    [Fact]
    public void ZeroSimTick_ChangesNothing_TA8_3()
    {
        (CharacterSim sim, SaveModel save) = Make();
        SaveCharacterState state = save.Characters["miku"];

        sim.SimTick(0, new[] { MainUnit("miku", UnitState.Working) }, 100);

        Assert.Equal(50, state.Mood);
        Assert.Equal(0, state.Affection);
        Assert.Equal(0, state.GResetSimMs);
    }

    [Theory]
    [InlineData(UnitState.Working, 1)]
    [InlineData(UnitState.Asking, 0)]
    [InlineData(UnitState.Permission, 0)]
    [InlineData(UnitState.Humming, 0)]
    [InlineData(UnitState.Bored, -1)]
    public void MoodSource_PerMainState(UnitState state, int direction)
    {
        (CharacterSim sim, SaveModel save) = Make();

        sim.SimTick(Fx.Hour, new[] { MainUnit("miku", state) }, 0);

        Assert.Equal(direction, Math.Sign(save.Characters["miku"].Mood - 50));
    }

    [Fact]
    public void MoodSource_AnyWorkingUnitRises_UnassignedFalls()
    {
        (CharacterSim sim, SaveModel save) = Make(null, "miku", "rin");

        sim.SimTick(Fx.Hour, new[] { MainUnit("miku", UnitState.Bored), Sub("miku", UnitState.Working) }, 0);

        Assert.True(save.Characters["miku"].Mood > 50);
        Assert.True(save.Characters["rin"].Mood < 50);
    }

    [Fact]
    public void GrowthRate_ResetsToOne_DecaysLog_FloorsAt02_TA9_1()
    {
        (CharacterSim sim, SaveModel save) = Make();

        Assert.Equal(1, sim.GrowthRate("miku"), 9);
        save.SimClockMs = Fx.Hour;
        Assert.Equal(1 - (0.35 * Math.Log(2)), sim.GrowthRate("miku"), 9);
        Assert.Equal(0.757, sim.GrowthRate("miku"), 3);
        save.SimClockMs = 100 * Fx.Hour;
        Assert.Equal(0.2, sim.GrowthRate("miku"), 12);
    }

    [Fact]
    public void TimeGrowth_GFloorAndLowMood_Coefficient018_TA9_1()
    {
        (CharacterSim sim, SaveModel save) = Make();
        save.SimClockMs = 100 * Fx.Hour;
        save.Characters["miku"].Mood = 10;

        sim.SimTick(Fx.Hour, NoUnits, 0);

        Assert.Equal(10 * 0.18, save.Characters["miku"].Affection, 9);
    }

    [Fact]
    public void ActionGain_UsesMoodMultiplier_NoG_ThenResetsG()
    {
        (CharacterSim sim, SaveModel save) = Make();
        SaveCharacterState state = save.Characters["miku"];
        state.Mood = 80;
        save.SimClockMs = 100 * Fx.Hour;

        Reaction reaction = sim.Talk("miku", Fx.T0);

        Assert.Equal(ReactionKind.Normal, reaction.Kind);
        Assert.Equal(2 * 1.1, state.Affection, 9);
        Assert.Equal(100 * Fx.Hour, state.GResetSimMs);
        Assert.Equal(1, sim.GrowthRate("miku"), 9);
    }

    [Fact]
    public void Pet_SpecialAtFifth_HighStageLikes_LowStageRefuses_TA9_2()
    {
        (CharacterSim high, SaveModel highSave) = Make();
        highSave.Characters["miku"].Affection = 600;
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(ReactionKind.Normal, high.Pet("miku", Fx.T0 + i).Kind);
        }

        Reaction like = high.Pet("miku", Fx.T0 + 5);
        Assert.Equal(ReactionKind.SpecialLike, like.Kind);
        Assert.Equal(600 + 8 + 7, highSave.Characters["miku"].Affection, 9);

        (CharacterSim low, SaveModel lowSave) = Make();
        lowSave.Characters["miku"].Affection = 300;
        for (int i = 0; i < 4; i++)
        {
            low.Pet("miku", Fx.T0 + i);
        }

        lowSave.SimClockMs = 5 * Fx.Hour;
        double before = lowSave.Characters["miku"].Affection;
        Reaction refuse = low.Pet("miku", Fx.T0 + 5);
        Assert.Equal(ReactionKind.SpecialRefuse, refuse.Kind);
        Assert.Equal(before, lowSave.Characters["miku"].Affection);
        Assert.Equal(0, lowSave.Characters["miku"].GResetSimMs);
        Assert.Equal(ReactionKind.SpecialRefuse, low.Pet("miku", Fx.T0 + 6).Kind);
    }

    [Fact]
    public void Talk_FifthRefuses_NewWindowAfterTenMinutes_TA9_3()
    {
        (CharacterSim sim, SaveModel save) = Make();
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(ReactionKind.Normal, sim.Talk("miku", Fx.T0 + (i * Fx.Min)).Kind);
        }

        Assert.Equal(ReactionKind.Refuse, sim.Talk("miku", Fx.T0 + (5 * Fx.Min)).Kind);
        Assert.Equal(ReactionKind.Refuse, sim.Talk("miku", Fx.T0 + (9 * Fx.Min)).Kind);
        Assert.Equal("dialogue.talk.refuse", sim.Talk("miku", Fx.T0 + (9 * Fx.Min)).LineKey);

        Assert.Equal(ReactionKind.Normal, sim.Talk("miku", Fx.T0 + (10 * Fx.Min)).Kind);
        Assert.Equal(new StreakState(Fx.T0 + (10 * Fx.Min), 1), save.Streaks["miku"]["talk"]);
    }

    [Fact]
    public void Streak_ClockWentBack_StartsNewWindow()
    {
        (CharacterSim sim, SaveModel save) = Make();
        sim.Talk("miku", Fx.T0);
        sim.Talk("miku", Fx.T0 + 1);

        sim.Talk("miku", Fx.T0 - Fx.Hour);

        Assert.Equal(new StreakState(Fx.T0 - Fx.Hour, 1), save.Streaks["miku"]["talk"]);
    }

    [Fact]
    public void Gift_BigThenSmallWithinSixHours_LastBigUnchanged_TA9_4()
    {
        (CharacterSim sim, SaveModel save) = Make();
        SaveCharacterState state = save.Characters["miku"];

        sim.Gift("miku", "f1", Fx.T0);
        Assert.Equal(30, state.Affection, 9);
        Assert.Equal(Fx.T0, save.LastBigGiftMs["miku"]);

        sim.Gift("miku", "f2", Fx.T0 + (6 * Fx.Hour) - 1);
        Assert.Equal(31, state.Affection, 9);
        Assert.Equal(Fx.T0, save.LastBigGiftMs["miku"]);

        sim.Gift("miku", "f3", Fx.T0 + (6 * Fx.Hour));
        Assert.Equal(61, state.Affection, 9);
        Assert.Equal(Fx.T0 + (6 * Fx.Hour), save.LastBigGiftMs["miku"]);
    }

    [Fact]
    public void Gift_RefusedSnack_ChangesNoAffectionOrLimit_TA9_4()
    {
        (CharacterSim sim, SaveModel save) = Make();
        sim.Snack("miku", Fx.T0);
        sim.Snack("miku", Fx.T0 + 1);
        SaveCharacterState state = save.Characters["miku"];
        double affection = state.Affection;
        double mood = state.Mood;

        Reaction reaction = sim.Gift("miku", "baguette", Fx.T0 + 2);

        Assert.Equal(ReactionKind.Full, reaction.Kind);
        Assert.Equal(affection, state.Affection);
        Assert.Equal(mood, state.Mood);
        Assert.False(save.LastBigGiftMs.ContainsKey("miku"));
    }

    [Fact]
    public void Snack_AcceptedAddsMoodAndAffection_ThirdIsFull()
    {
        (CharacterSim sim, SaveModel save) = Make();
        SaveCharacterState state = save.Characters["miku"];

        Assert.Equal(ReactionKind.Normal, sim.Snack("miku", Fx.T0).Kind);
        Assert.Equal(55, state.Mood, 9);
        Assert.Equal(3, state.Affection, 9);
        Assert.Equal(ReactionKind.Normal, sim.Snack("miku", Fx.T0 + 1).Kind);
        Reaction full = sim.Snack("miku", Fx.T0 + 2);

        Assert.Equal(ReactionKind.Full, full.Kind);
        Assert.Equal("dialogue.snack.full", full.LineKey);
        Assert.Equal(60, state.Mood, 9);
    }

    [Fact]
    public void Snack_ExceptionPair_AlwaysLikes_NotCounted()
    {
        GameData data = Fx.Data with
        {
            Items = Fx.Data.Items with { SnackExceptions = new[] { new SnackException("miku", "_basic") } },
        };
        (CharacterSim sim, SaveModel save) = Make(data);

        for (int i = 0; i < 5; i++)
        {
            Reaction reaction = sim.Snack("miku", Fx.T0 + i);
            Assert.Equal(ReactionKind.Like, reaction.Kind);
            Assert.Equal("eat", reaction.PoseKey);
        }

        Assert.False(save.Streaks.ContainsKey("miku"));
    }

    [Fact]
    public void Cheer_CooldownPerUnitInstance_NewInstanceCheersAtOnce_TA9_5()
    {
        (CharacterSim sim, SaveModel save) = Make();

        Assert.Equal(ReactionKind.Normal, sim.Cheer("s1#aA", "miku", Fx.T0).Kind);
        Assert.Equal(ReactionKind.Invalid, sim.Cheer("s1#aA", "miku", Fx.T0 + (59 * Fx.Sec)).Kind);
        Assert.Equal(ReactionKind.Normal, sim.Cheer("s1#aB", "miku", Fx.T0 + (59 * Fx.Sec)).Kind);
        Assert.Equal(ReactionKind.Normal, sim.Cheer("s1#aA", "miku", Fx.T0 + (60 * Fx.Sec)).Kind);
        Assert.Equal(6, save.Characters["miku"].Affection, 9);
    }

    [Fact]
    public void StageUp_IsRaised_AffectionStopsAtMax()
    {
        (CharacterSim sim, SaveModel save) = Make();
        var raised = new List<(string, int)>();
        sim.StageUp += (id, stage) => raised.Add((id, stage));
        save.Characters["miku"].Affection = 99;

        sim.Talk("miku", Fx.T0);
        Assert.Equal(new[] { ("miku", 2) }, raised);

        save.Characters["miku"].Affection = 1_999;
        sim.Talk("miku", Fx.T0 + 1);
        Assert.Equal(2_000, save.Characters["miku"].Affection);
        Assert.Equal(6, sim.StageOf("miku"));
    }

    [Fact]
    public void TurnXp_LogCapped_TA12_1()
    {
        Assert.Equal(0, CharacterSim.TurnXp(0, Fx.Data.Economy.XpTurnCap));
        Assert.Equal(20, CharacterSim.TurnXp(1_048_575, Fx.Data.Economy.XpTurnCap), 12);
        Assert.Equal(20, CharacterSim.TurnXp(1L << 30, Fx.Data.Economy.XpTurnCap));
        Assert.Equal(Math.Log2(1001), CharacterSim.TurnXp(1_000, Fx.Data.Economy.XpTurnCap), 12);
    }

    [Fact]
    public void AddTurnXp_Accumulates()
    {
        (CharacterSim sim, SaveModel save) = Make();

        sim.AddTurnXp("miku", 1);
        sim.AddTurnXp("miku", 3);

        Assert.Equal(3, save.Characters["miku"].Xp, 12);
    }

    [Fact]
    public void AddTurnXp_CapComesFromData()
    {
        Assert.Equal(20, Fx.Data.Economy.XpTurnCap);
        GameData data = Fx.Data with { Economy = Fx.Data.Economy with { XpTurnCap = 7.5 } };
        (CharacterSim sim, SaveModel save) = Make(data);

        Assert.Equal(7.5, sim.AddTurnXp("miku", 1L << 30));
        Assert.Equal(7.5, save.Characters["miku"].Xp);
    }

    [Fact]
    public void Dialogue_PicksStateThenStageThenMood()
    {
        (CharacterSim sim, SaveModel save) = Make();

        Assert.Equal("dialogue.talk.normal.mid", sim.Talk("miku", Fx.T0).LineKey);
        sim.SimTick(0, new[] { MainUnit("miku", UnitState.Working) }, 0);
        Assert.Equal("dialogue.talk.normal.working", sim.Talk("miku", Fx.T0 + 1).LineKey);
        sim.SimTick(0, NoUnits, 0);
        save.Characters["miku"].Affection = 600;
        Reaction close = sim.Talk("miku", Fx.T0 + 2);
        Assert.Equal("dialogue.talk.normal.close", close.LineKey);
        Assert.Equal("react", close.PoseKey);
    }

    [Fact]
    public void Rename_ValidatesThroughR7_NoGrowthReset()
    {
        (CharacterSim sim, SaveModel save) = Make();
        save.SimClockMs = 5 * Fx.Hour;

        Assert.Equal("rename.error.empty", sim.Rename("miku", "   ").ReasonKey);
        Assert.Equal("rename.error.too_long", sim.Rename("miku", new string('a', 13)).ReasonKey);
        Assert.True(sim.Rename("miku", "  Hatsune  ").Ok);
        Assert.Equal("Hatsune", save.Roster[0].DisplayName);
        Assert.Equal(0, save.Characters["miku"].GResetSimMs);
    }

    [Fact]
    public void ToggleFavorite_MostRecentFirst_NoAffectionChange()
    {
        (CharacterSim sim, SaveModel save) = Make(null, "miku", "rin");

        sim.ToggleFavorite("miku", Fx.T0);
        sim.ToggleFavorite("rin", Fx.T0 + 1);
        Assert.Equal(new[] { "rin", "miku" }, save.Favorites.ConvertAll(f => f.CharId));
        sim.ToggleFavorite("rin", Fx.T0 + 2);
        Assert.Equal(new[] { "miku" }, save.Favorites.ConvertAll(f => f.CharId));
        Assert.Equal(0, save.Characters["miku"].Affection);
    }

    [Fact]
    public void OffDutyBonus_AddsAndClamps()
    {
        (CharacterSim sim, SaveModel save) = Make();
        sim.OffDutyBonus("miku");
        Assert.Equal(53, save.Characters["miku"].Mood, 9);
        save.Characters["miku"].Mood = 99;
        sim.OffDutyBonus("miku");
        Assert.Equal(100, save.Characters["miku"].Mood, 9);
    }
}
