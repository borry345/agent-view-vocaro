using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G3 tester, F5 recruit. Numbers come from economy.json recruit.cost_bands (n=2: 0, n=3..5: 1500, n=6..10: 4000),
/// recruit.pick_until_roster_size (5) and dorm.json char_cap (grade 1: 2, 2: 4, 3: 6, 4: 8, 5: 10).
/// </summary>
public sealed class F5_RecruitTests
{
    private static SaveModel SaveOf(long balance, int grade, int members)
    {
        string[] order = { "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito", "meiko", "kasane_teto", "akita_neru", "otomachi_una", "adachi_rei" };
        SaveModel save = Fx.Save(balance, order.Take(members).ToArray());
        save.Dorm.Grade = grade;
        return save;
    }

    [Fact]
    public void FirstRun_DormCapIsAtLeastTwo()
    {
        using var g = new G3Rig(new SaveModel());
        g.E.CompleteOnboarding(g.Wall);

        Assert.Equal(1, g.Snap.DormGrade);
        Assert.True(g.E.State.Economy.CurrentGrade().CharCap >= 2);
        Assert.True(g.Preview(CommandKinds.Recruit, target: "kagamine_rin").Ok);
    }

    [Fact]
    public void SecondMember_IsFree_AtZeroBalance()
    {
        using var g = new G3Rig(SaveOf(0, 1, 1));

        TxResult preview = g.Preview(CommandKinds.Recruit, target: "kagamine_rin");
        TxResult cmd = g.Do(CommandKinds.Recruit, target: "kagamine_rin");

        Assert.True(preview.Ok);
        Assert.Equal(0, preview.Cost);
        Assert.True(cmd.Ok);
        Assert.Equal(0, g.Save.Economy.Balance);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, g.Snap.Roster.Select(r => r.CharId));
    }

    [Theory]
    [InlineData(3, 2, 1500)]
    [InlineData(4, 2, 1500)]
    [InlineData(5, 3, 1500)]
    public void ThirdToFifth_CostCheapBand_BoundaryExactBalanceAndOneShort(int n, int grade, long cost)
    {
        // Roster before recruiting has n-1 members; grade chosen so cap >= n.
        using var short1 = new G3Rig(SaveOf(cost - 1, grade, n - 1));
        TxResult fail = short1.Do(CommandKinds.Recruit, target: "otomachi_una");
        Assert.False(fail.Ok);
        Assert.Equal("tx.insufficient_funds", fail.ReasonKey);
        Assert.Equal(cost - 1, short1.Save.Economy.Balance);
        Assert.Equal(n - 1, short1.Save.Roster.Count);

        using var exact = new G3Rig(SaveOf(cost, grade, n - 1));
        TxResult ok = exact.Do(CommandKinds.Recruit, target: "otomachi_una");
        Assert.True(ok.Ok);
        Assert.Equal(cost, ok.Cost);
        Assert.Equal(0, exact.Save.Economy.Balance);
        Assert.Equal(n, exact.Save.Roster.Count);
    }

    [Theory]
    [InlineData(6, 3, 4000)]
    [InlineData(8, 4, 4000)]
    [InlineData(10, 5, 4000)]
    public void SixthAndLater_CostExpensiveBand_BoundaryAndBelow(int n, int grade, long cost)
    {
        using var shortOne = new G3Rig(SaveOf(cost - 1, grade, n - 1));
        TxResult fail = shortOne.Do(CommandKinds.Recruit);
        Assert.False(fail.Ok);
        Assert.Equal("tx.insufficient_funds", fail.ReasonKey);
        Assert.Equal(cost - 1, shortOne.Save.Economy.Balance);

        using var exact = new G3Rig(SaveOf(cost + 7, grade, n - 1));
        Assert.True(exact.Do(CommandKinds.Recruit).Ok);
        Assert.Equal(7, exact.Save.Economy.Balance);
        Assert.Equal(n, exact.Save.Roster.Count);
    }

    [Fact]
    public void CostBands_ReadFromData_AndMatchRecruitCost()
    {
        var bands = Fx.Data.Economy.Recruit.CostBands;
        Assert.Equal(new long[] { 0, 1500, 4000 }, bands.Select(b => b.Cost).ToArray());
        Assert.Equal(new[] { 2, 3, 6 }, bands.Select(b => b.MinN).ToArray());
        Assert.Equal(new[] { 2, 5, 10 }, bands.Select(b => b.MaxN).ToArray());
        using var g = new G3Rig(SaveOf(0, 1, 1));
        var cost = new Dictionary<int, long> { [2] = 0, [3] = 1500, [4] = 1500, [5] = 1500, [6] = 4000, [10] = 4000 };
        Assert.All(cost, kv => Assert.Equal(kv.Value, g.E.State.Economy.RecruitCost(kv.Key)));
        Assert.Equal(1500, g.E.State.Economy.RecruitCost(5));
        Assert.Equal(4000, g.E.State.Economy.RecruitCost(6));
    }

    [Fact]
    public void Insufficient_NothingHappens_BalanceAndRosterUnchanged()
    {
        using var g = new G3Rig(SaveOf(100, 2, 2));

        TxResult r = g.Do(CommandKinds.Recruit, target: "megurine_luka");

        Assert.False(r.Ok);
        Assert.Equal(100, g.Save.Economy.Balance);
        Assert.Equal(2, g.Save.Roster.Count);
        Assert.DoesNotContain("recruit", g.ChronicleTypes());
    }

    [Theory]
    [InlineData(1, 2, "kagamine_rin")]
    [InlineData(2, 4, "megurine_luka")]
    [InlineData(3, 6, null)]
    public void RosterAtDormCap_RefusedEvenWithPlentyOfFunds_PickAndGacha(int grade, int members, string? pick)
    {
        using var g = new G3Rig(SaveOf(10_000_000, grade, members));

        TxResult preview = g.Preview(CommandKinds.Recruit, target: pick);
        TxResult cmd = g.Do(CommandKinds.Recruit, target: pick);

        Assert.False(preview.Ok);
        Assert.Equal("recruit.roster_full", preview.ReasonKey);
        Assert.False(cmd.Ok);
        Assert.Equal(members, g.Save.Roster.Count);
        Assert.Equal(10_000_000, g.Save.Economy.Balance);
    }

    [Fact]
    public void AfterUpgrade_RecruitUpToNewCap()
    {
        SaveModel save = SaveOf(3_000 + 1500 + 1500, 1, 2);
        using var g = new G3Rig(save);
        Assert.Equal("recruit.roster_full", g.Preview(CommandKinds.Recruit, target: "megurine_luka").ReasonKey);

        Assert.True(g.Do(CommandKinds.StartUpgrade).Ok);
        // dorm.json grade 2: upgrade_duration_min 120.
        g.Jump(2 * Fx.Hour);

        Assert.Equal(2, g.Snap.DormGrade);
        Assert.True(g.Do(CommandKinds.Recruit, target: "megurine_luka").Ok);
        Assert.True(g.Do(CommandKinds.Recruit, target: "kaito").Ok);
        Assert.Equal(4, g.Save.Roster.Count);
        Assert.Equal("recruit.roster_full", g.Do(CommandKinds.Recruit, target: "meiko").ReasonKey);
    }

    [Fact]
    public void PickPhase_PlayerChoosesAnyCandidate_InvalidOrMissingPickRefused()
    {
        using var g = new G3Rig(SaveOf(100_000, 3, 4)); // n = 5 is still a pick (pick_until_roster_size 5)

        Assert.Equal("recruit.pick_required", g.Do(CommandKinds.Recruit).ReasonKey);
        Assert.Equal("recruit.invalid_pick", g.Do(CommandKinds.Recruit, target: "hatsune_miku").ReasonKey);
        Assert.Equal("recruit.invalid_pick", g.Do(CommandKinds.Recruit, target: "nobody").ReasonKey);
        Assert.Equal(4, g.Save.Roster.Count);

        Assert.True(g.Do(CommandKinds.Recruit, target: "adachi_rei").Ok);
        Assert.Equal("adachi_rei", g.Save.Roster.Last().CharId);
        Assert.Equal(98_500, g.Save.Economy.Balance);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void GachaPhase_PickIgnored_NeverAlreadyOnRoster_Reproducible(int seed)
    {
        // Sixth member: pick is ignored; the draw is one of the not-yet-rostered characters (Economy.Recruit: rng.Next).
        string[] members = { "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito" };
        string Run()
        {
            SaveModel save = Fx.Save(100_000, members);
            save.Dorm.Grade = 3;
            using var g = new G3Rig(save, seed: seed);
            TxResult r = g.Do(CommandKinds.Recruit, target: "hatsune_miku"); // a rostered pick must not matter in the gacha phase
            Assert.True(r.Ok);
            Assert.Equal(96_000, g.Save.Economy.Balance);
            string drawn = g.Save.Roster.Last().CharId;
            Assert.DoesNotContain(drawn, members);
            Assert.Equal(6, g.Save.Roster.Select(m => m.CharId).Distinct().Count());
            return drawn;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void GachaPhase_DifferentSeedsDrawDifferentCharacters_AndCoverNotOnlyOne()
    {
        var drawn = new HashSet<string>();
        for (int seed = 1; seed <= 30; seed++)
        {
            SaveModel save = Fx.Save(100_000, "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito");
            save.Dorm.Grade = 3;
            using var g = new G3Rig(save, seed: seed);
            Assert.True(g.Do(CommandKinds.Recruit).Ok);
            drawn.Add(g.Save.Roster.Last().CharId);
        }

        Assert.True(drawn.Count >= 3, "30 seeds should reach at least 3 of the 5 candidates, got " + drawn.Count);
        Assert.Subset(new HashSet<string> { "meiko", "kasane_teto", "akita_neru", "otomachi_una", "adachi_rei" }, drawn);
    }

    [Fact]
    public void GachaPhase_LastCandidate_IsTheOnlyPossibleDraw()
    {
        SaveModel save = SaveOf(100_000, 5, 9);

        using var g = new G3Rig(save);
        TxResult r = g.Do(CommandKinds.Recruit);

        Assert.True(r.Ok);
        Assert.Equal("adachi_rei", g.Save.Roster.Last().CharId);
        Assert.Equal(96_000, g.Save.Economy.Balance);
    }

    [Fact]
    public void Preview_IsSideEffectFree_AndCostIsTheChargeOnAcceptance()
    {
        SaveModel save = Fx.Save(5_000, "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito");
        save.Dorm.Grade = 3;
        using var g = new G3Rig(save, seed: 4);
        string[] before = g.Save.Roster.Select(m => m.CharId).ToArray();

        TxResult p1 = g.Preview(CommandKinds.Recruit);
        TxResult p2 = g.Preview(CommandKinds.Recruit);
        Assert.Equal(p1, p2);
        Assert.Equal(4000, p1.Cost);
        Assert.Equal(before, g.Save.Roster.Select(m => m.CharId).ToArray());
        Assert.Equal(5_000, g.Save.Economy.Balance);

        // The previews drew nothing: the real command equals the same seed run without previews.
        g.Do(CommandKinds.Recruit);
        SaveModel save2 = Fx.Save(5_000, "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito");
        save2.Dorm.Grade = 3;
        using var g2 = new G3Rig(save2, seed: 4);
        g2.Do(CommandKinds.Recruit);
        Assert.Equal(g2.Save.Roster.Last().CharId, g.Save.Roster.Last().CharId);
    }

    [Fact]
    public void Recruit_WritesChronicleRecruitEvent_WithCharacter()
    {
        using var g = new G3Rig(SaveOf(0, 1, 1));

        g.Do(CommandKinds.Recruit, target: "kagamine_rin");

        List<System.Text.Json.JsonElement> lines = Fx.Lines(g.Rig.ChroniclePath);
        System.Text.Json.JsonElement rec = lines.Single(l => l.GetProperty("type").GetString() == "recruit");
        Assert.Equal("kagamine_rin", rec.GetProperty("char").GetString());
        Assert.True(g.Rig.Flusher.MarkDirtyCalls > 0);
    }

    [Fact]
    public void Recruit_FillsOldestNullSessionFirst_Immediately()
    {
        SaveModel save = SaveOf(100_000, 2, 1);
        using var g = new G3Rig(save);
        g.Open("A", @"C:\work\a");
        g.Advance(Fx.Sec);
        g.Open("B", @"C:\work\b");
        g.Advance(Fx.Sec);
        g.Open("C", @"C:\work\c");
        Assert.Null(g.Snap.Assignments.Single(a => a.Sid == "B").CharId);
        Assert.Null(g.Snap.Assignments.Single(a => a.Sid == "C").CharId);

        Assert.True(g.Do(CommandKinds.Recruit, target: "kagamine_rin").Ok);

        Assert.Equal("kagamine_rin", g.Snap.Assignments.Single(a => a.Sid == "B").CharId);
        Assert.Null(g.Snap.Assignments.Single(a => a.Sid == "C").CharId);
        Assert.Equal("hatsune_miku", g.Snap.Assignments.Single(a => a.Sid == "A").CharId);
    }

    [Fact]
    public void NullSessions_DoNotCountTowardRosterCapOrCostBand()
    {
        SaveModel save = SaveOf(0, 1, 1);
        using var g = new G3Rig(save);
        g.Open("A", @"C:\work\a");
        g.Open("B", @"C:\work\b");
        g.Open("C", @"C:\work\c");

        // Two null sessions exist but n is still 2 (free, and under cap 2).
        TxResult p = g.Preview(CommandKinds.Recruit, target: "kagamine_rin");
        Assert.True(p.Ok);
        Assert.Equal(0, p.Cost);
        Assert.True(g.Do(CommandKinds.Recruit, target: "kagamine_rin").Ok);
        Assert.Equal(0, g.Save.Economy.Balance);
        Assert.Equal(2, g.E.State.Roster.ActiveCount());
        // Roster now equals the cap (2): the remaining null session does not raise it.
        Assert.Equal("recruit.roster_full", g.Preview(CommandKinds.Recruit, target: "kagamine_len").ReasonKey);
    }

    [Fact]
    public void ButtonDisabledReason_NoCandidates_ExposedViaPreviewAndSnapshot()
    {
        SaveModel save = SaveOf(1_000_000, 5, 10);
        using var g = new G3Rig(save);

        Assert.Empty(g.Snap.RecruitCandidates!);
        TxResult p = g.Preview(CommandKinds.Recruit);
        Assert.False(p.Ok);
        Assert.Equal("recruit.no_candidates", p.ReasonKey);
        Assert.True(Fx.Data.Strings.Strings.ContainsKey(p.ReasonKey!), "the disabled-button guidance string must exist");
    }
}
