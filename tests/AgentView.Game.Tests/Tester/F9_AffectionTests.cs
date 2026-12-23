using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G3 tester, F9 affection and the seven targeted actions. Numbers: affection.json (initial 0, stage_thresholds
/// [0,100,300,600,1000,1500], max 2000, rate_per_sim_hour 10, growth k 0.35 tau 1 h g_min 0.2 g_max 1, gains talk 2 / snack 3 /
/// pet 2 / pet_special_bonus 5 / gift_big 30 / gift_small 1 / cheer 2, pet_high_stage_min 4), interactions.json (window_min 10,
/// talk.refuse_at 5, snack.full_at 3, pet.special_at 5, cheer.cooldown_sec 60, gift.big_cooldown_h 6, rename.max_len 12),
/// mood.json multipliers 0.9 / 1.0 / 1.1, economy.json snack_cost 50, items.json baguette 120. Wall-clock actions use Jump.
/// </summary>
public sealed class F9_AffectionTests
{
    private const double Eps = 1e-6;
    private const long Window = 10 * Fx.Min;

    private static SaveModel Save(long balance = 0, params string[] roster) => Fx.Save(balance, roster);

    private static SaveModel WithMood(double mood, params string[] roster)
    {
        SaveModel s = Fx.Save(0, roster);
        s.Characters["hatsune_miku"].Mood = mood;
        return s;
    }

    private static double Aff(G3Rig g, string c = "hatsune_miku") => g.Save.Characters[c].Affection;

    private static void GoTo(G3Rig g, long wall) => g.Jump(wall - g.Wall);

    // Makes g < 1: the sim clock is 20 h past the last reset (g clamps at g_min).
    private static void AgeG(G3Rig g, string c = "hatsune_miku")
    {
        g.Save.SimClockMs = 20 * Fx.Hour;
        g.Save.Characters[c].GResetSimMs = 0;
    }

    private static bool Reset(G3Rig g, string c = "hatsune_miku") => g.Save.Characters[c].GResetSimMs == g.Save.SimClockMs;

    private static double ExpectedG(double hours) => Math.Clamp(1 - (0.35 * Math.Log(1 + hours)), 0.2, 1);

    private static string Item(G3Rig g, string defId) => g.Save.Furniture.Last(f => f.DefId == defId).Iid;

    // ----- common criteria -----

    [Fact]
    public void Initial_IsZero_Independent_PerCharacter()
    {
        using var g = new G3Rig(Save(0, "hatsune_miku", "kagamine_rin"));
        Assert.Equal(0, Fx.Data.Affection.Initial);
        Assert.Equal(0, g.Char("hatsune_miku").Affection, Eps);
        Assert.Equal(0, g.Char("kagamine_rin").Affection, Eps);

        g.Do(CommandKinds.Pet, "kagamine_rin");

        Assert.Equal(0, Aff(g, "hatsune_miku"), Eps);
        Assert.Equal(2, Aff(g, "kagamine_rin"), Eps);
    }

    [Fact]
    public void RestingWithoutSession_StillGrowsWithTime_ByRateTimesG()
    {
        using var g = new G3Rig(Save());

        g.Advance(Fx.Min);

        // 10 per h x g(1/60 h) x multiplier 1.0 x (1/60) h.
        Assert.Equal(10 * ExpectedG(1d / 60) / 60, Aff(g), 9);
        Assert.True(Aff(g) > 0);
    }

    [Fact]
    public void GrowthRate_IsOneAfterReset_LogDecay_NeverBelowPointTwo()
    {
        using var g = new G3Rig(Save());
        double previous = 2;
        foreach (double hours in new[] { 0d, 0.25, 0.5, 1, 2, 5, 8, 9, 10, 20, 1000 })
        {
            g.Save.SimClockMs = (long)(hours * Fx.Hour);
            g.Save.Characters["hatsune_miku"].GResetSimMs = 0;
            double v = g.E.State.Characters.GrowthRate("hatsune_miku");
            Assert.Equal(ExpectedG(hours), v, 9);
            Assert.InRange(v, 0.2, 1);
            Assert.True(v <= previous);
            previous = v;
        }

        g.Save.SimClockMs = 0;
        Assert.Equal(1, g.E.State.Characters.GrowthRate("hatsune_miku"), 12);
        g.Save.SimClockMs = Fx.Hour;
        Assert.Equal(1 - (0.35 * Math.Log(2)), g.E.State.Characters.GrowthRate("hatsune_miku"), 9);
    }

    [Theory]
    [InlineData(10.0, 0.9)]
    [InlineData(50.0, 1.0)]
    [InlineData(90.0, 1.1)]
    public void TimeGain_IsGTimesMoodMultiplier(double mood, double multiplier)
    {
        using var g = new G3Rig(WithMood(mood));
        double hours = 1d / 60;

        g.Advance(Fx.Min);

        Assert.Equal(10 * ExpectedG(hours) * multiplier * hours, Aff(g), 9);
    }

    [Fact]
    public void TimeGain_GAtFloorAndLowMood_CoefficientIsPoint18_NoReclamp()
    {
        SaveModel save = WithMood(10);
        using var g = new G3Rig(save);
        AgeG(g);

        g.Advance(Fx.Min);

        // 10/h x 0.2 x 0.9 = 1.8 per hour -> 0.03 per minute.
        Assert.Equal(0.03, Aff(g), 9);
    }

    [Fact]
    public void ActionGain_IsDataTimesMultiplier_WithoutG_ThenGResetsToOne()
    {
        using var g = new G3Rig(Save());
        AgeG(g);
        Assert.Equal(0.2, g.E.State.Characters.GrowthRate("hatsune_miku"), 9);

        g.Do(CommandKinds.Pet, "hatsune_miku");

        Assert.Equal(2, Aff(g), Eps); // not 2 x 0.2
        Assert.Equal(1, g.E.State.Characters.GrowthRate("hatsune_miku"), 12);
    }

    [Fact]
    public void AppOff_GDoesNotDecay_AffectionStaysPut()
    {
        using var g = new G3Rig(Save());
        g.Advance(30 * Fx.Min);
        double gBefore = g.E.State.Characters.GrowthRate("hatsune_miku");
        double affBefore = Aff(g);

        g.Jump(5 * Fx.Hour); // a gap tick: no simulation time

        Assert.Equal(gBefore, g.E.State.Characters.GrowthRate("hatsune_miku"), 12);
        Assert.Equal(affBefore, Aff(g), 12);
    }

    [Fact]
    public void Affection_NeverDecreases_UnderAnyMoodOrSession()
    {
        using var g = new G3Rig(WithMood(0));
        double last = Aff(g);
        g.Open("A");
        for (int i = 0; i < 180; i++)
        {
            g.Advance(Fx.Min);
            double now = Aff(g);
            Assert.True(now >= last, "affection dropped at minute " + i);
            last = now;
            if (i == 60)
            {
                g.Event("Stop", "A");
            }
        }
    }

    [Fact]
    public void Max_StopsAtLastStageCap_FlagShown()
    {
        SaveModel save = Save();
        save.Characters["hatsune_miku"].Affection = 1999;
        using var g = new G3Rig(save);

        g.Do(CommandKinds.Pet, "hatsune_miku");
        g.Advance(10 * Fx.Min);
        g.Do(CommandKinds.Pet, "hatsune_miku");

        Assert.Equal(2000, Aff(g), Eps);
        Assert.True(g.Char("hatsune_miku").AffectionMax);
        Assert.Equal(6, g.Char("hatsune_miku").Stage);
        Assert.Equal(2000, Fx.Data.Affection.Max);
    }

    [Fact]
    public void StageCrossing_RecordsChronicleStageUp_OnceWithStageNumber()
    {
        SaveModel save = Save();
        save.Characters["hatsune_miku"].Affection = 99;
        using var g = new G3Rig(save);

        g.Do(CommandKinds.Talk, "hatsune_miku"); // 99 + 2 = 101 -> stage 2

        List<JsonElement> lines = Fx.Lines(g.Rig.ChroniclePath).Where(l => l.GetProperty("type").GetString() == "affection_stage_up").ToList();
        Assert.Single(lines);
        Assert.Equal("hatsune_miku", lines[0].GetProperty("char").GetString());
        Assert.Equal(2, lines[0].GetProperty("params").GetProperty("stage").GetInt32());
        g.Do(CommandKinds.Pet, "hatsune_miku"); // still stage 2
        Assert.Single(Fx.Lines(g.Rig.ChroniclePath), l => l.GetProperty("type").GetString() == "affection_stage_up");
    }

    [Fact]
    public void StageCrossing_ByTime_AlsoRecords()
    {
        SaveModel save = Save();
        save.Characters["hatsune_miku"].Affection = 99.99;
        using var g = new G3Rig(save);

        g.Advance(Fx.Min);

        Assert.Equal(2, g.Char("hatsune_miku").Stage);
        Assert.Contains("affection_stage_up", g.ChronicleTypes());
    }

    [Fact]
    public void DifferentStage_SameAction_PicksDifferentLine()
    {
        string LineAt(double affection)
        {
            SaveModel save = Save();
            save.Characters["hatsune_miku"].Affection = affection;
            using var g = new G3Rig(save);
            g.Do(CommandKinds.Talk, "hatsune_miku");
            return g.Last!.LineKey;
        }

        // dialogue.json default set: talk/normal with min_stage 4 ("close") outranks the mood-band line.
        Assert.Equal("dialogue.talk.normal.mid", LineAt(0));
        // The line is chosen after the talk gain (+2): 597 -> 599 is stage 3, 598 -> 600 is stage 4.
        Assert.Equal("dialogue.talk.normal.mid", LineAt(597));
        Assert.Equal("dialogue.talk.normal.close", LineAt(598));
    }

    [Fact]
    public void StageCountBoundariesAndGrowthNumbers_ReadFromData_OverrideChangesStage()
    {
        using var dir = new TempDirectory();
        string json = G3.Edited("affection.json", n =>
        {
            var arr = n["stage_thresholds"]!.AsArray();
            arr[1] = 50; // second stage starts at 50 instead of 100
            n["gains"]!["talk"] = 7;
        });
        GameData data = G3.DataWith(dir, "affection.json", json);
        using var g = new G3Rig(Save(), data);

        g.Do(CommandKinds.Talk, "hatsune_miku");

        Assert.Equal(7, Aff(g), Eps);
        Assert.Equal(1, g.Char("hatsune_miku").Stage);
        g.Save.Characters["hatsune_miku"].Affection = 50;
        Assert.Equal(2, g.Char("hatsune_miku").Stage);
        // Default data: affection 50 is still stage 1.
        using var d = new G3Rig(Save());
        d.Save.Characters["hatsune_miku"].Affection = 50;
        Assert.Equal(1, d.Char("hatsune_miku").Stage);
    }

    [Fact]
    public void ActionList_IsSevenKinds_NoPhoto()
    {
        string[] kinds = typeof(CommandKinds).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToArray();
        string[] targeted = { "talk", "snack", "pet", "gift", "gift_furniture", "cheer", "rename", "favorite" };
        Assert.All(targeted, t => Assert.Contains(t, kinds));
        Assert.DoesNotContain(kinds, k => k.Contains("photo", StringComparison.OrdinalIgnoreCase)
                                          || k.Contains("picture", StringComparison.OrdinalIgnoreCase));
        using var g = new G3Rig(Save());
        Assert.Equal("command.unknown", g.Do("photo", "hatsune_miku").ReasonKey);
    }

    // ----- streak window -----

    [Fact]
    public void Talk_FourNormal_FifthAndLaterRefuse_SameRefusalLine_UntilWindowEnds()
    {
        using var g = new G3Rig(Save());
        var kinds = new List<ReactionKind>();
        var lines = new List<string>();
        for (int i = 0; i < 8; i++)
        {
            Assert.True(g.Do(CommandKinds.Talk, "hatsune_miku").Ok);
            kinds.Add(g.Last!.Kind);
            lines.Add(g.Last!.LineKey);
        }

        Assert.Equal(new[] { ReactionKind.Normal, ReactionKind.Normal, ReactionKind.Normal, ReactionKind.Normal }, kinds.Take(4).ToArray());
        Assert.All(kinds.Skip(4), k => Assert.Equal(ReactionKind.Refuse, k));
        Assert.Single(lines.Skip(4).Distinct());
        Assert.Equal("dialogue.talk.refuse", lines[4]);
        Assert.Equal(0, g.Save.Economy.Balance); // talk is free
    }

    [Fact]
    public void Talk_Window_CountsFromFirstAction_NotExtended_RestartsAtExactlyTenMinutes()
    {
        using var g = new G3Rig(Save());
        long t0 = g.Wall;
        g.Do(CommandKinds.Talk, "hatsune_miku"); // window starts at t0, count 1
        GoTo(g, t0 + (9 * Fx.Min));
        g.Do(CommandKinds.Talk, "hatsune_miku"); // count 2; does not extend the window
        GoTo(g, t0 + Window - 1);
        g.Do(CommandKinds.Talk, "hatsune_miku"); // count 3 (still the old window)
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        Assert.Equal(3, g.Save.Streaks["hatsune_miku"]["talk"].Count);

        GoTo(g, t0 + Window); // exactly first action + window: counter reset, this action opens a new window
        g.Do(CommandKinds.Talk, "hatsune_miku");
        Assert.Equal(new StreakState(t0 + Window, 1), g.Save.Streaks["hatsune_miku"]["talk"]);
        for (int i = 0; i < 3; i++)
        {
            g.Do(CommandKinds.Talk, "hatsune_miku");
            Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        }

        g.Do(CommandKinds.Talk, "hatsune_miku"); // 5th in the new window
        Assert.Equal(ReactionKind.Refuse, g.Last!.Kind);
    }

    [Fact]
    public void Streaks_PerCharacterAndPerAction()
    {
        using var g = new G3Rig(Save(0, "hatsune_miku", "kagamine_rin"));
        for (int i = 0; i < 4; i++)
        {
            g.Do(CommandKinds.Talk, "hatsune_miku");
        }

        g.Do(CommandKinds.Talk, "kagamine_rin");
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind); // rin has her own counter
        g.Do(CommandKinds.Pet, "hatsune_miku");
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind); // pet has its own counter
        g.Do(CommandKinds.Talk, "hatsune_miku");
        Assert.Equal(ReactionKind.Refuse, g.Last!.Kind); // miku's 5th talk
    }

    [Fact]
    public void Streak_WindowElapsesOnWallClock_WhileAppWasOff()
    {
        SaveModel save = Save();
        long afterRestartWall;
        using (var first = new G3Rig(save))
        {
            for (int i = 0; i < 4; i++)
            {
                first.Do(CommandKinds.Talk, "hatsune_miku");
            }

            afterRestartWall = first.Wall + Window;
        }

        using var second = new G3Rig(save);
        second.Jump(Window); // restart 10 minutes later (a gap, so no sim time)
        Assert.Equal(afterRestartWall, second.Wall);

        second.Do(CommandKinds.Talk, "hatsune_miku");

        Assert.Equal(ReactionKind.Normal, second.Last!.Kind);
        Assert.Equal(1, save.Streaks["hatsune_miku"]["talk"].Count);
    }

    [Fact]
    public void DataFile_DrivesRefuseAtAndWindow()
    {
        using var dir = new TempDirectory();
        string json = G3.Edited("interactions.json", n =>
        {
            n["talk"]!["refuse_at"] = 2;
            n["window_min"] = 1;
        });
        GameData data = G3.DataWith(dir, "interactions.json", json);
        using var g = new G3Rig(Save(), data);

        g.Do(CommandKinds.Talk, "hatsune_miku");
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        g.Do(CommandKinds.Talk, "hatsune_miku");
        Assert.Equal(ReactionKind.Refuse, g.Last!.Kind);
        g.Jump(Fx.Min); // window_min 1 -> new window
        g.Do(CommandKinds.Talk, "hatsune_miku");
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
    }

    // ----- g reset rules -----

    [Fact]
    public void Talk_NormalResetsG_RefuseDoesNot()
    {
        using var g = new G3Rig(Save());
        AgeG(g);
        g.Do(CommandKinds.Talk, "hatsune_miku");
        Assert.True(Reset(g));

        for (int i = 0; i < 3; i++)
        {
            g.Do(CommandKinds.Talk, "hatsune_miku");
        }

        AgeG(g);
        double before = Aff(g);
        g.Do(CommandKinds.Talk, "hatsune_miku"); // 5th: refuse
        Assert.Equal(ReactionKind.Refuse, g.Last!.Kind);
        Assert.False(Reset(g));
        Assert.Equal(before, Aff(g), 12);
    }

    [Fact]
    public void Snack_Accepted_PaysAndRaisesBothGauges_ThirdIsFull_NoPayNoChangeNoReset()
    {
        SaveModel save = Save(1_000);
        using var g = new G3Rig(save);

        TxResult a = g.Do(CommandKinds.Snack, "hatsune_miku");
        Assert.True(a.Ok);
        Assert.Equal(50, a.Cost);
        Assert.Equal(950, g.Save.Economy.Balance);
        Assert.Equal(3, Aff(g), Eps); // snack gain 3 x multiplier 1.0
        Assert.Equal(55, g.Char("hatsune_miku").Mood, Eps);
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        g.Do(CommandKinds.Snack, "hatsune_miku");
        Assert.Equal(900, g.Save.Economy.Balance);

        AgeG(g);
        double aff = Aff(g);
        double mood = g.Char("hatsune_miku").Mood;
        TxResult third = g.Do(CommandKinds.Snack, "hatsune_miku");
        Assert.True(third.Ok);
        Assert.Equal(ReactionKind.Full, g.Last!.Kind);
        Assert.Equal(900, g.Save.Economy.Balance);
        Assert.Equal(aff, Aff(g), 12);
        Assert.Equal(mood, g.Char("hatsune_miku").Mood, 12);
        Assert.False(Reset(g));
        // Baseline 3: the preview does not predict the reaction; it still says Ok with the cost an accepted snack would charge.
        TxResult preview = g.Preview(CommandKinds.Snack, "hatsune_miku");
        Assert.True(preview.Ok);
        Assert.Equal(50, preview.Cost);
    }

    [Fact]
    public void Snack_AcceptedResetsG_AndAffectionUsesMultiplier()
    {
        SaveModel save = WithMood(80);
        save.Economy.Balance = 100;
        using var g = new G3Rig(save);
        AgeG(g);

        g.Do(CommandKinds.Snack, "hatsune_miku");

        Assert.Equal(3 * 1.1, Aff(g), Eps);
        Assert.True(Reset(g));
    }

    [Theory]
    [InlineData(49, false)]
    [InlineData(50, true)]
    public void Snack_FundsBoundary_BelowCostNothingHappens(long balance, bool accepted)
    {
        using var g = new G3Rig(Save(balance));

        TxResult r = g.Do(CommandKinds.Snack, "hatsune_miku");

        Assert.Equal(accepted, r.Ok);
        Assert.Equal(accepted ? 0 : balance, g.Save.Economy.Balance);
        Assert.Equal(accepted ? 3 : 0, Aff(g), Eps);
        if (!accepted)
        {
            Assert.Equal("tx.insufficient_funds", r.ReasonKey);
            Assert.Equal(50, g.Char("hatsune_miku").Mood, Eps);
            Assert.Null(g.Last);
            Assert.False(g.Save.Streaks.ContainsKey("hatsune_miku"));
        }
    }

    [Fact]
    public void Pet_Normal_ResetsG_FifthIsSpecial_HighStageLikesAndAddsBonus()
    {
        SaveModel save = Save();
        save.Characters["hatsune_miku"].Affection = 592; // after four pets: 600 = stage 4 (pet_high_stage_min 4)
        using var g = new G3Rig(save);
        for (int i = 0; i < 4; i++)
        {
            g.Do(CommandKinds.Pet, "hatsune_miku");
            Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        }

        Assert.Equal(600, Aff(g), Eps);
        AgeG(g);
        g.Do(CommandKinds.Pet, "hatsune_miku");

        Assert.Equal(ReactionKind.SpecialLike, g.Last!.Kind);
        Assert.Equal(607, Aff(g), Eps); // 2 + special bonus 5
        Assert.True(Reset(g));
        g.Do(CommandKinds.Pet, "hatsune_miku"); // 6th: the same special reaction repeats
        Assert.Equal(ReactionKind.SpecialLike, g.Last!.Kind);
        Assert.Equal(614, Aff(g), Eps);
    }

    [Fact]
    public void Pet_LowStageSpecial_RefusesNoAffectionChangeNoGReset()
    {
        SaveModel save = Save();
        save.Characters["hatsune_miku"].Affection = 591; // after four pets: 599 = stage 3, one short of stage 4
        using var g = new G3Rig(save);
        for (int i = 0; i < 4; i++)
        {
            g.Do(CommandKinds.Pet, "hatsune_miku");
        }

        Assert.Equal(599, Aff(g), Eps);
        AgeG(g);
        g.Do(CommandKinds.Pet, "hatsune_miku");

        Assert.Equal(ReactionKind.SpecialRefuse, g.Last!.Kind);
        Assert.Equal(599, Aff(g), Eps);
        Assert.False(Reset(g));
        g.Do(CommandKinds.Pet, "hatsune_miku");
        Assert.Equal(ReactionKind.SpecialRefuse, g.Last!.Kind);
        Assert.Equal(0, g.Save.Economy.Balance);
    }

    // ----- gift -----

    private static G3Rig WithFurnitureStock(SaveModel save, params string[] defIds)
    {
        var g = new G3Rig(save);
        g.E.State.Economy.EnsureDefaultFurniture(); // desk floor 0 and bed floor 3, before any purchase
        g.Save.Economy.Balance = 100_000;
        foreach (string d in defIds)
        {
            g.Do(CommandKinds.BuyFurniture, target: d);
        }

        return g;
    }

    [Fact]
    public void GiftFurniture_BigThenSmallWithinSixHours_ReferenceTimeOnlyOnBig_PerCharacter()
    {
        using G3Rig g = WithFurnitureStock(Save(0, "hatsune_miku", "kagamine_rin"), "plant", "plant", "plant", "plant", "plant", "plant");
        long t0 = g.Wall;
        string[] iids = g.Save.Furniture.Where(f => f.DefId == "plant").Select(f => f.Iid).ToArray();

        g.Do(CommandKinds.GiftFurniture, "hatsune_miku", iids[0]);
        Assert.Equal(30, Aff(g), Eps);
        Assert.Equal(t0, g.Save.LastBigGiftMs["hatsune_miku"]);

        GoTo(g, t0 + Fx.Hour);
        g.Do(CommandKinds.GiftFurniture, "hatsune_miku", iids[1]);
        Assert.Equal(31, Aff(g), Eps); // small = 1
        Assert.Equal(t0, g.Save.LastBigGiftMs["hatsune_miku"]); // reference time not refreshed

        g.Do(CommandKinds.GiftFurniture, "kagamine_rin", iids[2]);
        Assert.Equal(30, Aff(g, "kagamine_rin"), Eps); // rin's limit is her own: first gift is big
        Assert.Equal(t0 + Fx.Hour, g.Save.LastBigGiftMs["kagamine_rin"]);
        Assert.Equal(t0, g.Save.LastBigGiftMs["hatsune_miku"]);

        GoTo(g, t0 + (6 * Fx.Hour) - 1);
        g.Do(CommandKinds.GiftFurniture, "hatsune_miku", iids[3]);
        Assert.Equal(32, Aff(g), Eps); // one ms short of six hours: still small
        Assert.Equal(t0, g.Save.LastBigGiftMs["hatsune_miku"]);

        GoTo(g, t0 + (6 * Fx.Hour));
        g.Do(CommandKinds.GiftFurniture, "hatsune_miku", iids[4]);
        Assert.Equal(62, Aff(g), 4); // exactly six hours: big again (the 1 ms step from the previous GoTo adds ~3e-6 of time growth)
        Assert.Equal(t0 + (6 * Fx.Hour), g.Save.LastBigGiftMs["hatsune_miku"]);
    }

    [Fact]
    public void GiftLimit_Persists_AcrossRestart_AndFlowsOnWallClockWhileOff()
    {
        SaveModel save = Save();
        long bigAt;
        string next;
        using (G3Rig first = WithFurnitureStock(save, "plant", "plant", "plant"))
        {
            first.Do(CommandKinds.GiftFurniture, "hatsune_miku", Item(first, "plant"));
            bigAt = first.Save.LastBigGiftMs["hatsune_miku"];
            next = first.Save.Furniture.Last(f => f.DefId == "plant" && f.OwnerChar is null).Iid;
        }

        using (var second = new G3Rig(save))
        {
            second.Jump(Fx.Hour);
            second.Do(CommandKinds.GiftFurniture, "hatsune_miku", next);
            Assert.Equal(31, Aff(second), Eps); // limit still running after the restart
            Assert.Equal(bigAt, second.Save.LastBigGiftMs["hatsune_miku"]);
            second.Jump(6 * Fx.Hour); // the app "was off": wall time still passes
            string third = second.Save.Furniture.Last(f => f.DefId == "plant" && f.OwnerChar is null).Iid;
            second.Do(CommandKinds.GiftFurniture, "hatsune_miku", third);
            Assert.Equal(61, Aff(second), Eps);
        }
    }

    [Fact]
    public void GiftFurniture_OwnerMarkedAndAutoPlacedOnFreeSlotOfItsType_NoRegiftNoTransfer()
    {
        using G3Rig g = WithFurnitureStock(Save(0, "hatsune_miku", "kagamine_rin"), "poster", "sofa", "plant");
        string poster = Item(g, "poster");
        string sofa = Item(g, "sofa");
        int comfortBefore = g.Snap.Comfort;

        Assert.True(g.Do(CommandKinds.GiftFurniture, "hatsune_miku", poster).Ok);
        Assert.True(g.Do(CommandKinds.GiftFurniture, "hatsune_miku", sofa).Ok);

        FurnitureView p = g.Snap.Furniture!.Single(f => f.Iid == poster);
        FurnitureView s = g.Snap.Furniture!.Single(f => f.Iid == sofa);
        Assert.Equal("hatsune_miku", p.OwnerChar);
        Assert.Equal("wall", p.Placed!.SlotType);
        Assert.InRange(p.Placed.Index, 0, 1); // dorm.json grade 1: two wall slots
        Assert.Equal("hatsune_miku", s.OwnerChar);
        Assert.Equal("floor", s.Placed!.SlotType);
        Assert.InRange(s.Placed.Index, 0, 3);
        Assert.Equal(comfortBefore + 3 + 15, g.Snap.Comfort); // placed gifts count toward comfort
        // Already owned: cannot be gifted again to anyone, and Preview agrees.
        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "kagamine_rin", poster).ReasonKey);
        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "hatsune_miku", poster).ReasonKey);
        Assert.False(g.Preview(CommandKinds.GiftFurniture, "kagamine_rin", sofa).Ok);
        Assert.Equal("hatsune_miku", g.Snap.Furniture!.Single(f => f.Iid == poster).OwnerChar);
    }

    [Fact]
    public void GiftFurniture_AutoPlacement_FollowsSeed_AndOnlyEmptySlots()
    {
        var seen = new HashSet<int>();
        for (int seed = 1; seed <= 25; seed++)
        {
            SaveModel save = Save();
            using var g = new G3Rig(save, seed: seed);
            g.E.State.Economy.EnsureDefaultFurniture(); // desk floor 0, bed floor 3
            g.Save.Economy.Balance = 10_000;
            g.Do(CommandKinds.BuyFurniture, target: "plant");
            g.Do(CommandKinds.GiftFurniture, "hatsune_miku", Item(g, "plant"));
            FurnitureView plant = g.Snap.Furniture!.Single(f => f.DefId == "plant");
            Assert.Contains(plant.Placed!.Index, new[] { 1, 2 }); // free floor slots of grade 1
            seen.Add(plant.Placed.Index);
        }

        Assert.Equal(2, seen.Count); // random choice: both free slots are reachable across seeds
    }

    [Fact]
    public void GiftFurniture_NoFreeSlot_StaysInStorageWithOwner_NoComfort()
    {
        using G3Rig g = WithFurnitureStock(Save(), "plant", "plant", "plant", "sofa");
        g.E.State.Economy.EnsureDefaultFurniture();
        List<string> plants = g.Save.Furniture.Where(f => f.DefId == "plant").Select(f => f.Iid).ToList();
        g.Do(CommandKinds.Place, target: plants[0], slot: new SlotRef("floor", 1));
        g.Do(CommandKinds.Place, target: plants[1], slot: new SlotRef("floor", 2)); // floor 0..3 all taken now
        int comfort = g.Snap.Comfort;
        string sofa = Item(g, "sofa");

        TxResult r = g.Do(CommandKinds.GiftFurniture, "hatsune_miku", sofa);

        Assert.True(r.Ok);
        FurnitureView v = g.Snap.Furniture!.Single(f => f.Iid == sofa);
        Assert.Equal("hatsune_miku", v.OwnerChar);
        Assert.Null(v.Placed);
        Assert.Equal(comfort, g.Snap.Comfort);
        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "hatsune_miku", sofa).ReasonKey);
    }

    [Fact]
    public void GiftFurniture_DefaultPlacedAndNonexistent_NotAllowed_NothingChanges()
    {
        using G3Rig g = WithFurnitureStock(Save(), "plant");
        g.E.State.Economy.EnsureDefaultFurniture();
        string desk = g.Save.Furniture.Single(f => f.DefId == "desk_basic").Iid;
        string plant = Item(g, "plant");
        g.Do(CommandKinds.Place, target: plant, slot: new SlotRef("floor", 1));

        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "hatsune_miku", desk).ReasonKey);
        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "hatsune_miku", plant).ReasonKey); // placed in the room
        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "hatsune_miku", "f999").ReasonKey);
        Assert.Equal("gift.not_allowed", g.Do(CommandKinds.GiftFurniture, "hatsune_miku").ReasonKey);
        Assert.Equal(0, Aff(g), Eps);
        Assert.All(g.Save.Furniture, f => Assert.Null(f.OwnerChar));
        Assert.False(g.Save.LastBigGiftMs.ContainsKey("hatsune_miku"));
    }

    [Fact]
    public void GiftSnackItem_Consumes_CountsIntoSnackStreak_FullIsNotConsumedAndSpendsNoLimit()
    {
        SaveModel save = Save(10_000);
        save.Items["baguette"] = 5;
        using var g = new G3Rig(save);
        long t0 = g.Wall;
        g.Do(CommandKinds.Snack, "hatsune_miku");
        g.Do(CommandKinds.Snack, "hatsune_miku"); // snack streak 2
        double aff = Aff(g);
        double mood = g.Char("hatsune_miku").Mood;

        TxResult r = g.Do(CommandKinds.Gift, "hatsune_miku", "baguette"); // the 3rd snack-type action in the window: full

        Assert.True(r.Ok);
        Assert.Equal(ReactionKind.Full, g.Last!.Kind);
        Assert.Equal(5, g.Snap.Items!["baguette"]); // not consumed
        Assert.Equal(aff, Aff(g), 12);
        Assert.Equal(mood, g.Char("hatsune_miku").Mood, 12);
        Assert.False(g.Save.LastBigGiftMs.ContainsKey("hatsune_miku")); // six-hour limit untouched

        GoTo(g, t0 + Window);
        g.Do(CommandKinds.Gift, "hatsune_miku", "baguette"); // new window: accepted, big
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        Assert.Equal(4, g.Snap.Items!["baguette"]);
        Assert.Equal(aff + 30, Aff(g), Eps);
        Assert.Equal(mood + 5, g.Char("hatsune_miku").Mood, Eps);
        Assert.Equal(t0 + Window, g.Save.LastBigGiftMs["hatsune_miku"]);
    }

    [Fact]
    public void GiftSnackItem_AcceptedResetsG_AndSmallWithinLimit()
    {
        SaveModel save = Save();
        save.Items["negi"] = 3;
        using var g = new G3Rig(save);
        long t0 = g.Wall;
        g.Do(CommandKinds.Gift, "hatsune_miku", "negi");
        AgeG(g);
        GoTo(g, t0 + Window); // new snack window, still inside six hours
        g.Save.SimClockMs = 20 * Fx.Hour;

        g.Do(CommandKinds.Gift, "hatsune_miku", "negi");

        Assert.Equal(31, Aff(g), Eps);
        Assert.True(Reset(g));
        Assert.Equal(1, g.Snap.Items!["negi"]);
    }

    [Fact]
    public void GiftSnackItem_NotInStock_NotAllowed_NoStockNoGift()
    {
        using var g = new G3Rig(Save());
        TxResult p = g.Preview(CommandKinds.Gift, "hatsune_miku", "baguette");
        TxResult r = g.Do(CommandKinds.Gift, "hatsune_miku", "baguette");

        Assert.False(p.Ok);
        Assert.Equal("gift.not_allowed", r.ReasonKey);
        Assert.Equal(0, Aff(g), Eps);
    }

    [Fact]
    public void SnackException_Empty_InData_ExceptionPairAlwaysLikes_OthersStillFull()
    {
        Assert.Empty(Fx.Data.Items.SnackExceptions);
        using var dir = new TempDirectory();
        string json = G3.Edited("items.json", n =>
        {
            n["snack_exceptions"]!.AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse("{\"char_id\":\"hatsune_miku\",\"item_id\":\"negi\"}"));
        });
        GameData data = G3.DataWith(dir, "items.json", json);
        SaveModel save = Save();
        save.Items["negi"] = 10;
        save.Items["baguette"] = 10;
        using var g = new G3Rig(save, data);

        for (int i = 0; i < 6; i++)
        {
            g.Do(CommandKinds.Gift, "hatsune_miku", "negi");
            Assert.Equal(ReactionKind.Like, g.Last!.Kind);
        }

        Assert.Equal(4, g.Snap.Items!["negi"]); // eaten every time
        Assert.False(g.Save.Streaks.TryGetValue("hatsune_miku", out Dictionary<string, StreakState>? s) && s.ContainsKey("snack"));
        // The exception does not leak to other items: three baguettes in the window end in full.
        g.Do(CommandKinds.Gift, "hatsune_miku", "baguette");
        g.Do(CommandKinds.Gift, "hatsune_miku", "baguette");
        g.Do(CommandKinds.Gift, "hatsune_miku", "baguette");
        Assert.Equal(ReactionKind.Full, g.Last!.Kind);
        Assert.Equal(8, g.Snap.Items!["baguette"]);
    }

    // ----- cheer -----

    [Fact]
    public void Cheer_OnlyWhileWorking_FreeSpecificReaction_RaisesAffection_ResetsG()
    {
        using var g = new G3Rig(Save(500));
        g.Open("A");
        string unit = g.MainUnitId("A");
        AgeG(g);

        TxResult r = g.Do(CommandKinds.Cheer, target: unit);

        Assert.True(r.Ok);
        Assert.Equal(0, r.Cost);
        Assert.Equal(500, g.Save.Economy.Balance);
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        Assert.Equal("cheer", Fx.Data.Poses.Actions["cheer"]);
        Assert.Equal(2, Aff(g), Eps);
        Assert.True(Reset(g));
    }

    [Fact]
    public void Cheer_NotWorkingUnits_Refused()
    {
        using var g = new G3Rig(Save());
        g.Open("A");
        string unit = g.MainUnitId("A");
        g.Event("PermissionRequest", "A", tool: "Bash");
        Assert.Equal("cheer.not_working", g.Do(CommandKinds.Cheer, target: unit).ReasonKey);
        Assert.Equal("cheer.not_working", g.Preview(CommandKinds.Cheer, target: unit).ReasonKey);
        g.Event("PostToolUse", "A", tool: "Bash");
        g.Event("Stop", "A");
        Assert.Equal("cheer.not_working", g.Do(CommandKinds.Cheer, target: unit).ReasonKey); // humming
        Assert.Equal("tx.invalid_target", g.Do(CommandKinds.Cheer, target: "nope#m1").ReasonKey);
        Assert.Equal(0, Aff(g), Eps);
        Assert.False(g.Save.CheerCooldowns.ContainsKey(unit));
    }

    [Fact]
    public void Cheer_Cooldown60s_PerUnit_InvalidInsideNoChangeNoReset_SeparateForSubAgent_NoStreakSpecial()
    {
        using var g = new G3Rig(Save());
        g.Open("A");
        g.Event("SubagentStart", "A", aid: "X");
        string main = g.MainUnitId("A");
        string sub = AgentView.Core.Assign.UnitIds.SubInstanceId("A", "X");
        long t0 = g.Wall;
        AgeG(g);

        g.Do(CommandKinds.Cheer, target: main);
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        double aff = Aff(g);
        g.Save.Characters["hatsune_miku"].GResetSimMs = 0;
        GoTo(g, t0 + (60 * Fx.Sec) - 1);
        aff = Aff(g); // time growth of the 59.999 s step is not part of the cheer
        TxResult inside = g.Do(CommandKinds.Cheer, target: main);
        Assert.True(inside.Ok);
        Assert.Equal(ReactionKind.Invalid, g.Last!.Kind);
        Assert.Equal(aff, Aff(g), 12);
        Assert.False(Reset(g));
        // Baseline 3: the preview does not predict the cooldown reaction.
        Assert.True(g.Preview(CommandKinds.Cheer, target: main).Ok);

        g.Do(CommandKinds.Cheer, target: sub); // the sub-agent unit has its own cooldown
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        Assert.Equal(aff + 2, Aff(g), Eps);

        GoTo(g, t0 + (60 * Fx.Sec)); // exactly cooldown_sec after the cheer
        g.Do(CommandKinds.Cheer, target: main);
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);

        // Ten more cheers a minute apart: always the same plain reaction, never a special one.
        for (int i = 0; i < 10; i++)
        {
            g.Advance(60 * Fx.Sec);
            g.Do(CommandKinds.Cheer, target: main);
            Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
        }
    }

    [Fact]
    public void Cheer_CooldownRunsOnWallClockThroughAppOffGap()
    {
        using var g = new G3Rig(Save());
        g.Open("A");
        string main = g.MainUnitId("A");
        g.Do(CommandKinds.Cheer, target: main);
        g.Jump(10 * Fx.Min); // gap: no simulation, wall still moves

        g.Do(CommandKinds.Cheer, target: main);

        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
    }

    [Fact]
    public void Cheer_ReusedUnitNumberAfterClockOut_DoesNotInheritCooldown()
    {
        using var g = new G3Rig(Save());
        g.Open("A");
        string first = g.MainUnitId("A");
        g.Do(CommandKinds.Cheer, target: first);
        g.Event("SessionEnd", "A");

        g.Open("B", @"C:\work\b"); // the freed unit number is used again by a new session / assignment
        string second = g.MainUnitId("B");
        Assert.NotEqual(first, second);
        g.Do(CommandKinds.Cheer, target: second);

        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
    }

    [Fact]
    public void Cheer_SameSessionIdReopened_NewInstanceDoesNotInheritCooldown()
    {
        using var g = new G3Rig(Save());
        g.Open("A");
        string first = g.MainUnitId("A");
        g.Do(CommandKinds.Cheer, target: first);
        g.Event("SessionEnd", "A");
        g.Open("A");
        string again = g.MainUnitId("A");

        g.Do(CommandKinds.Cheer, target: again);

        Assert.NotEqual(first, again);
        Assert.Equal(ReactionKind.Normal, g.Last!.Kind);
    }

    // ----- rename -----

    [Theory]
    [InlineData("a", true)]
    [InlineData("가나다라마바사아자차카타", true)] // 12 characters
    [InlineData("가나다라마바사아자차카타하", false)] // 13 characters
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("\t\n", false)]
    public void Rename_LengthBoundaries_OneToTwelve(string name, bool accepted)
    {
        using var g = new G3Rig(Save());

        TxResult r = g.Do(CommandKinds.Rename, "hatsune_miku", text: name);

        Assert.Equal(accepted, r.Ok);
        if (accepted)
        {
            Assert.Equal(name, g.Char("hatsune_miku").DisplayName);
        }
        else
        {
            Assert.NotNull(r.ReasonKey);
            Assert.StartsWith("rename.error.", r.ReasonKey, StringComparison.Ordinal);
            Assert.Equal(Fx.Str("char.hatsune_miku.name"), g.Char("hatsune_miku").DisplayName);
            Assert.DoesNotContain("rename", g.ChronicleTypes());
        }
    }

    [Fact]
    public void Rename_DuplicateNameAllowed_ChronicleRecorded_NoStreak_NoGReset_NoAffection()
    {
        using var g = new G3Rig(Save(0, "hatsune_miku", "kagamine_rin"));
        AgeG(g);
        string rinName = g.Char("kagamine_rin").DisplayName;

        for (int i = 0; i < 12; i++)
        {
            Assert.True(g.Do(CommandKinds.Rename, "hatsune_miku", text: rinName).Ok); // same name as another character
            g.Advance(Fx.Sec); // chronicle ignores an exact duplicate of "char|type|ts"
        }

        Assert.Equal(rinName, g.Char("hatsune_miku").DisplayName);
        Assert.Equal(12, g.ChronicleTypes().Count(t => t == "rename"));
        Assert.False(Reset(g));
        Assert.Equal(12 * 10 * 0.2 / 3600, Aff(g), 6); // only 12 s of time growth at g = 0.2 (aged above), no rename gain
        Assert.False(g.Save.Streaks.ContainsKey("hatsune_miku"));
        Assert.Null(g.Last); // no reaction at all
        Assert.Equal("hatsune_miku", g.Snap.Roster.First().CharId);
    }

    [Fact]
    public void Rename_SurvivesRestart_InSaveRoster()
    {
        SaveModel save = Save();
        using (var first = new G3Rig(save))
        {
            first.Do(CommandKinds.Rename, "hatsune_miku", text: "하치");
        }

        using var second = new G3Rig(save);
        Assert.Equal("하치", second.Char("hatsune_miku").DisplayName);
        Assert.Equal("하치", save.Roster.Single().DisplayName);
    }

    [Fact]
    public void Rename_MaxLenFromDataFile()
    {
        using var dir = new TempDirectory();
        string json = G3.Edited("interactions.json", n => n["rename"]!["max_len"] = 3);
        GameData data = G3.DataWith(dir, "interactions.json", json);
        using var g = new G3Rig(Save(), data);

        Assert.True(g.Do(CommandKinds.Rename, "hatsune_miku", text: "abc").Ok);
        Assert.False(g.Do(CommandKinds.Rename, "hatsune_miku", text: "abcd").Ok);
    }

    // ----- favorite -----

    [Fact]
    public void Favorite_Toggles_MultipleAllowed_MostRecentFirst_NoCostNoStreakNoAffectionNoReset()
    {
        using var g = new G3Rig(Save(77, "hatsune_miku", "kagamine_rin", "kagamine_len"));
        AgeG(g);

        void Fav(string c)
        {
            double before = Aff(g);
            Assert.True(g.Do(CommandKinds.Favorite, c).Ok);
            Assert.Equal(before, Aff(g), 12);
            Assert.False(Reset(g));
            Assert.Equal(77, g.Save.Economy.Balance);
        }

        Fav("hatsune_miku");
        g.Advance(Fx.Sec);
        Fav("kagamine_rin");
        Assert.Equal(new[] { "kagamine_rin", "hatsune_miku" }, g.Snap.FavoriteOrder);
        Fav("kagamine_rin"); // off
        Assert.Equal(new[] { "hatsune_miku" }, g.Snap.FavoriteOrder);
        for (int i = 0; i < 10; i++)
        {
            Fav("kagamine_len"); // no streak limit: toggles on and off, ten times
        }

        Assert.Equal(new[] { "hatsune_miku" }, g.Snap.FavoriteOrder);
        Assert.Null(g.Last);
        Assert.False(g.Save.Streaks.ContainsKey("hatsune_miku"));
    }

    [Fact]
    public void Favorite_SurvivesRestart_WithOrder()
    {
        SaveModel save = Save(0, "hatsune_miku", "kagamine_rin");
        using (var first = new G3Rig(save))
        {
            first.Do(CommandKinds.Favorite, "hatsune_miku");
            first.Advance(Fx.Sec);
            first.Do(CommandKinds.Favorite, "kagamine_rin");
        }

        using var second = new G3Rig(save);
        Assert.Equal(new[] { "kagamine_rin", "hatsune_miku" }, second.Snap.FavoriteOrder);
    }

    [Fact]
    public void Favorite_IsCalledBeforeFolderRegular_OnNewSessionAssignment()
    {
        const string Cwd = @"C:\work\alpha";
        using var g = new G3Rig(Save(0, "hatsune_miku", "kagamine_rin"));
        g.Open("A", Cwd);
        g.Event("SessionEnd", "A");
        g.Open("B", Cwd);
        Assert.Equal("hatsune_miku", g.Snap.Assignments.Single(a => a.Sid == "B").CharId); // regular of the folder
        g.Event("SessionEnd", "B");

        g.Do(CommandKinds.Favorite, "kagamine_rin");
        g.Open("C", Cwd);

        Assert.Equal("kagamine_rin", g.Snap.Assignments.Single(a => a.Sid == "C").CharId);
    }

    [Fact]
    public void Favorite_FirstSlotOnlyWhenMostRecentFavoritesMainUnitIsWorkingOrHumming()
    {
        // BodyLayout (F13) over a real Snapshot: zone 1 is the most recent favorite's desk, and only while it works or hums.
        SaveModel save = Save(0, "hatsune_miku", "kagamine_rin", "kagamine_len");
        using var g = new G3Rig(save);
        g.E.State.Economy.EnsureDefaultFurniture();
        g.Do(CommandKinds.Favorite, "hatsune_miku");
        g.Advance(Fx.Sec);
        g.Do(CommandKinds.Favorite, "kagamine_rin"); // rin is the most recent
        g.Open("A", @"C:\work\a"); // the most recent favorite (rin) is called first (F2)
        g.Open("B", @"C:\work\b"); // then the older favorite
        g.Open("C", @"C:\work\c");
        Assert.Equal("kagamine_rin", g.Snap.Assignments.Single(a => a.Sid == "A").CharId);
        Assert.Equal("hatsune_miku", g.Snap.Assignments.Single(a => a.Sid == "B").CharId);

        int ZoneOf(string charId)
        {
            BandModel snap = g.Snap;
            IReadOnlyList<BodyPlacement> bodies = BodyLayout.PlaceBodies(snap, g.E.State.Economy.CurrentGrade(), snap.SortKey,
                                                                         Fx.Data.Furniture.Furniture, Fx.Data.Poses);
            return bodies.Single(b => b.OverflowCount == 0 && b.CharId == charId && b.Aid is null).Zone;
        }

        Assert.Equal(1, ZoneOf("kagamine_rin")); // working
        Assert.NotEqual(1, ZoneOf("hatsune_miku")); // the older favorite works too but only the most recent one holds the first slot
        g.Event("Stop", "A"); // rin hums: still first
        Assert.Equal(1, ZoneOf("kagamine_rin"));
        g.Event("PermissionRequest", "A", tool: "Bash"); // rin waits on a permission: she loses the first slot
        Assert.NotEqual(1, ZoneOf("kagamine_rin"));
    }
}
