using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G3 tester, F8 boredom gauge. Numbers from mood.json: initial 50, range [0,100], bands low &lt; 33, high &gt;= 67,
/// rise_per_sim_hour 12, fall_per_sim_hour 6, comfort_effect 0.5, off_duty_bonus 3, snack_gain 5, affection multiplier
/// 0.9 / 1.0 / 1.1; furniture.json comfort_cap 100. Rise = 12 x f x h, fall = 6 / f x h with f = 1 + 0.5 x comfort / 100
/// (CharacterSim.SimTick). The clock is injected: every step advances wall and mono together, so all of it is simulation time.
/// </summary>
public sealed class F8_MoodTests
{
    private const double Eps = 1e-6;

    private static SaveModel SaveWithComfort(int comfort, params string[] roster)
    {
        SaveModel save = Fx.Save(0, roster);
        // plant: floor, comfort 5 each; indices far outside the grade's slots do not matter for the comfort sum.
        for (int i = 0; i < comfort / 5; i++)
        {
            save.Furniture.Add(G3.Item("p" + i, "plant", new SlotRef("floor", 100 + i)));
        }

        return save;
    }

    [Fact]
    public void Initial_IsDataValue50_RangeZeroToHundred_HigherMeansFuller()
    {
        using var g = new G3Rig(new SaveModel());
        g.E.CompleteOnboarding(g.Wall);

        Assert.Equal(50, Fx.Data.Mood.Initial);
        Assert.Equal(new double[] { 0, 100 }, Fx.Data.Mood.Range.ToArray());
        Assert.Equal(50, g.Char("hatsune_miku").Mood, 6);
    }

    [Fact]
    public void Working_Rises_OneHour_PlusTwelve_ClampedAtHundred()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");

        g.Advance(Fx.Hour);
        Assert.Equal(62, g.Char("hatsune_miku").Mood, 6);

        SaveModel nearTop = SaveWithComfort(0);
        nearTop.Characters["hatsune_miku"].Mood = 95;
        using var g2 = new G3Rig(nearTop);
        g2.Open("A");
        g2.Advance(Fx.Hour);
        Assert.Equal(100, g2.Char("hatsune_miku").Mood, 6);
    }

    [Fact]
    public void NoSession_Falls_OneHourMinusSix_ClampedAtZero()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Advance(Fx.Hour);
        Assert.Equal(44, g.Char("hatsune_miku").Mood, 6);

        SaveModel nearBottom = SaveWithComfort(0);
        nearBottom.Characters["hatsune_miku"].Mood = 3;
        using var g2 = new G3Rig(nearBottom);
        g2.Advance(Fx.Hour);
        Assert.Equal(0, g2.Char("hatsune_miku").Mood, 6);
    }

    [Fact]
    public void PermissionAsk_Holds()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Event("PermissionRequest", "A", tool: "Bash");
        Assert.Equal(UnitState.Permission, g.MainState("A"));

        g.Advance(Fx.Hour);

        Assert.Equal(50, g.Char("hatsune_miku").Mood, 6);
    }

    [Fact]
    public void AskingQuestion_Holds()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Signal(SignalKind.AskOpen, "A");
        Assert.Equal(UnitState.Asking, g.MainState("A"));

        g.Advance(Fx.Hour);

        Assert.Equal(50, g.Char("hatsune_miku").Mood, 6);
    }

    [Fact]
    public void Humming_WithinOneHourOfTurnEnd_Holds_ThenBoredFalls()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Advance(Fx.Min);
        double afterWork = g.Char("hatsune_miku").Mood; // 50 + 0.2
        g.Event("Stop", "A");
        Assert.Equal(UnitState.Humming, g.MainState("A"));

        g.Advance(30 * Fx.Min);
        Assert.Equal(UnitState.Humming, g.MainState("A"));
        Assert.Equal(afterWork, g.Char("hatsune_miku").Mood, 6);

        // timing.json humming_min = 60: past it the unit is bored ("심심해요") and the gauge falls.
        g.Advance(31 * Fx.Min);
        Assert.Equal(UnitState.Bored, g.MainState("A"));
        double bored0 = g.Char("hatsune_miku").Mood;
        g.Advance(Fx.Hour);
        Assert.Equal(UnitState.Bored, g.MainState("A"));
        Assert.Equal(bored0 - 6, g.Char("hatsune_miku").Mood, 5);
    }

    [Fact]
    public void AfterSessionEnd_RestingCharacterFalls()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Event("SessionEnd", "A");
        double start = g.Char("hatsune_miku").Mood;

        g.Advance(Fx.Hour);

        Assert.Equal(start - 6, g.Char("hatsune_miku").Mood, 6);
    }

    [Fact]
    public void OffDutyBonus_PlusThree_EachClose_AlsoAfterReopeningSameSessionId()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Event("SessionEnd", "A");
        Assert.Equal(53, g.Char("hatsune_miku").Mood, 6);

        g.Open("A");
        g.Event("SessionEnd", "A");
        Assert.Equal(56, g.Char("hatsune_miku").Mood, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)] // default desk + bed: f = 1.075
    [InlineData(100)] // comfort_cap: f = 1.5
    public void Comfort_RiseAndFallFollowTheFormula(int comfort)
    {
        double f = 1 + (0.5 * comfort / 100d);
        using var up = new G3Rig(SaveWithComfort(comfort));
        up.Open("A");
        up.Advance(Fx.Hour);
        Assert.Equal(50 + (12 * f), up.Char("hatsune_miku").Mood, 5);

        using var down = new G3Rig(SaveWithComfort(comfort));
        down.Advance(Fx.Hour);
        Assert.Equal(50 - (6 / f), down.Char("hatsune_miku").Mood, 5);
    }

    [Fact]
    public void Comfort_HighRoomRisesFasterAndFallsSlowerThanLowRoom()
    {
        using var low = new G3Rig(SaveWithComfort(0));
        using var high = new G3Rig(SaveWithComfort(100));
        low.Open("A");
        high.Open("A");
        low.Advance(Fx.Hour);
        high.Advance(Fx.Hour);
        Assert.True(high.Char("hatsune_miku").Mood > low.Char("hatsune_miku").Mood);

        using var lowIdle = new G3Rig(SaveWithComfort(0));
        using var highIdle = new G3Rig(SaveWithComfort(100));
        lowIdle.Advance(Fx.Hour);
        highIdle.Advance(Fx.Hour);
        Assert.True(highIdle.Char("hatsune_miku").Mood > lowIdle.Char("hatsune_miku").Mood);
    }

    [Theory]
    [InlineData(0.0, MoodBand.Low)]
    [InlineData(32.99, MoodBand.Low)]
    [InlineData(33.0, MoodBand.Mid)]
    [InlineData(66.99, MoodBand.Mid)]
    [InlineData(67.0, MoodBand.High)]
    [InlineData(100.0, MoodBand.High)]
    public void BandBoundaries_FromData_BoundaryBelongsUpward(double value, MoodBand expected)
    {
        Assert.Equal(33, Fx.Data.Mood.Bands.LowMaxExclusive);
        Assert.Equal(67, Fx.Data.Mood.Bands.HighMinInclusive);
        Assert.Equal(expected, CharacterSim.MoodBandOf(value, Fx.Data.Mood.Bands));

        SaveModel save = SaveWithComfort(0);
        save.Characters["hatsune_miku"].Mood = value;
        using var g = new G3Rig(save);
        Assert.Equal(expected, g.Char("hatsune_miku").MoodBand);
    }

    [Fact]
    public void BandBoundaries_ChangedInDataFile_ChangeTheVerdict()
    {
        using var dir = new TempDirectory();
        string json = G3.Edited("mood.json", n =>
        {
            n["bands"]!["low_max_exclusive"] = 20;
            n["bands"]!["high_min_inclusive"] = 80;
        });
        GameData data = G3.DataWith(dir, "mood.json", json);
        SaveModel save = SaveWithComfort(0);
        save.Characters["hatsune_miku"].Mood = 25;

        using var overridden = new G3Rig(save, data);
        using var defaults = new G3Rig(SaveCopyWithMood(25));

        Assert.Equal(MoodBand.Mid, overridden.Char("hatsune_miku").MoodBand);
        Assert.Equal(MoodBand.Low, defaults.Char("hatsune_miku").MoodBand);
    }

    private static SaveModel SaveCopyWithMood(double mood)
    {
        SaveModel s = SaveWithComfort(0);
        s.Characters["hatsune_miku"].Mood = mood;
        return s;
    }

    [Theory]
    [InlineData(10.0, 1.8)]
    [InlineData(32.9, 1.8)]
    [InlineData(33.0, 2.0)]
    [InlineData(50.0, 2.0)]
    [InlineData(66.9, 2.0)]
    [InlineData(67.0, 2.2)]
    [InlineData(95.0, 2.2)]
    public void ActionAffection_UsesBandMultiplier_OnPet(double mood, double expectedGain)
    {
        // affection.json gains.pet = 2; multiplier 0.9 / 1.0 / 1.1 by band; no g involved for actions.
        using var g = new G3Rig(SaveCopyWithMood(mood));

        g.Do(CommandKinds.Pet, "hatsune_miku");

        Assert.Equal(expectedGain, g.Char("hatsune_miku").Affection, 6);
    }

    [Fact]
    public void BandChange_ChangesTheDialoguePoolPicked()
    {
        string LineAt(double mood)
        {
            using var g = new G3Rig(SaveCopyWithMood(mood));
            g.Do(CommandKinds.Talk, "hatsune_miku");
            return g.Last!.LineKey;
        }

        // dialogue.json default set: talk/normal has one line per mood band (low / mid / high).
        Assert.Equal("dialogue.talk.normal.low", LineAt(10));
        Assert.Equal("dialogue.talk.normal.mid", LineAt(50));
        Assert.Equal("dialogue.talk.normal.high", LineAt(90));
    }

    [Fact]
    public void Productivity_CurrencyAndXpIndependentOfMood()
    {
        (long balance, double xp) Run(double mood)
        {
            using var g = new G3Rig(SaveCopyWithMood(mood));
            g.Open("A");
            g.E.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", g.Wall + Fx.Sec, 95_000) }));
            g.Event("Stop", "A");
            g.Advance(10 * Fx.Sec);
            g.E.Ingest(Fx.Batch(pollStart: g.Wall));
            return (g.Save.Economy.Balance, g.Save.Characters["hatsune_miku"].Xp);
        }

        (long balance, double xp) low = Run(0);
        (long balance, double xp) high = Run(100);

        Assert.Equal(9, low.balance); // economy.json tokens_per_unit 10000: 95000 -> 9 units, 5000 remainder
        Assert.Equal(low.balance, high.balance);
        Assert.Equal(low.xp, high.xp, 9);
    }

    [Fact]
    public void PerCharacter_Independent()
    {
        SaveModel save = SaveWithComfort(0, "hatsune_miku", "kagamine_rin");
        using var g = new G3Rig(save);
        g.Open("A"); // assigned to miku, rin stays without a session

        g.Advance(Fx.Hour);

        Assert.Equal(62, g.Char("hatsune_miku").Mood, 6);
        Assert.Equal(44, g.Char("kagamine_rin").Mood, 6);
    }

    [Fact]
    public void Snack_RaisesMoodByDataValue_AcceptedGiftToo_FullChangesNothing()
    {
        SaveModel save = SaveWithComfort(0);
        save.Economy.Balance = 10_000;
        save.Items["baguette"] = 5;
        using var g = new G3Rig(save);

        Assert.True(g.Do(CommandKinds.Snack, "hatsune_miku").Ok);
        Assert.Equal(55, g.Char("hatsune_miku").Mood, 6); // mood.json snack_gain = 5
        Assert.True(g.Do(CommandKinds.Gift, "hatsune_miku", "baguette").Ok);
        Assert.Equal(60, g.Char("hatsune_miku").Mood, 6);

        // The gift counted into the snack streak (2); the next snack is the 3rd = full (interactions.json snack.full_at 3).
        Assert.True(g.Do(CommandKinds.Snack, "hatsune_miku").Ok);
        Assert.Equal(ReactionKind.Full, g.Last!.Kind);
        Assert.Equal(60, g.Char("hatsune_miku").Mood, 6);
        Assert.Equal(10_000 - 50, g.Save.Economy.Balance); // the full snack was not charged
    }

    [Fact]
    public void AppOff_GapTick_MoodAndGrowthUnchanged()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Advance(10 * Fx.Min);
        double mood = g.Char("hatsune_miku").Mood;
        double aff = g.Char("hatsune_miku").Affection;
        double gValue = g.E.State.Characters.GrowthRate("hatsune_miku");
        long sim = g.Save.SimClockMs;

        g.Jump(Fx.Hour); // one tick over gap_threshold_sec (180): the app was not running, no simulation (1 h stays under the 180 min off-duty threshold)

        Assert.Equal(sim, g.Save.SimClockMs);
        Assert.Equal(mood, g.Char("hatsune_miku").Mood, 9);
        Assert.Equal(aff, g.Char("hatsune_miku").Affection, 9);
        Assert.Equal(gValue, g.E.State.Characters.GrowthRate("hatsune_miku"), 9);
    }

    [Fact]
    public void GateClosed_NoMoodChange()
    {
        using var g = new G3Rig(SaveWithComfort(0));
        g.Open("A");
        g.Advance(Fx.Min);
        double mood = g.Char("hatsune_miku").Mood;
        g.E.GateClosed(g.Wall);

        g.Advance(30 * Fx.Min);

        Assert.Equal(mood, g.Char("hatsune_miku").Mood, 9);
    }
}
