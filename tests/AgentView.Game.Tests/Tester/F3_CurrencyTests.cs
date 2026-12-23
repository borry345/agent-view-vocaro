using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G1 tester, F3: token total to currency through Engine.Ingest. Expected values are derived from economy.json
/// (conversion.tokens_per_unit, read from Fx.Data), never hard-coded. Existing Economy and Engine tests cover the converter
/// and the null-to-real cut; this file adds the engine level boundaries around them.
/// </summary>
public sealed class F3_CurrencyTests
{
    private const string CwdA = @"C:\g1\alpha";
    private const string CwdB = @"C:\g1\beta";

    // economy.json conversion.tokens_per_unit
    private static long PerUnit => Fx.Data.Economy.Conversion.TokensPerUnit;

    private static EngineRig Rig(long balance = 0, GameData? data = null, params string[] roster)
    {
        var rig = new EngineRig(Fx.Save(balance, roster), data);
        rig.Engine.Tick(Fx.T0, 0);
        return rig;
    }

    private static void Open(EngineRig rig, string sid, long ts, string cwd = CwdA) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("UserPromptSubmit", sid, ts, cwd: cwd) }));

    private static void Event(EngineRig rig, string ev, string sid, long ts, string? aid = null) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev(ev, sid, ts, aid) }));

    private static void Tokens(EngineRig rig, string sid, long ts, long total, string? aid = null) =>
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta(sid, ts, total, aid) }));

    [Fact]
    public void TokenTotal_ConvertsAtTheDataFileRate_WholeUnitsToBalance_RemainderKept()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);

        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), (3 * PerUnit) + 123);

        Assert.Equal(3, rig.Save.Economy.Balance);
        Assert.Equal(123, rig.Save.Economy.TokenRemainder);
        Assert.Equal(3, rig.Engine.Snapshot().Balance);
    }

    [Fact]
    public void TokensJustBelowOneUnit_GiveNothingYet_TheNextTokenCompletesIt()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);

        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), PerUnit - 1);
        Assert.Equal(0, rig.Save.Economy.Balance);
        Tokens(rig, "A", Fx.T0 + (3 * Fx.Sec), 1);

        Assert.Equal(1, rig.Save.Economy.Balance);
        Assert.Equal(0, rig.Save.Economy.TokenRemainder);
    }

    [Fact]
    public void ChangedRateInData_AppliesToLaterTokensOnly_AlreadyConvertedBalanceIsNotRecomputed()
    {
        // economy.json conversion.tokens_per_unit changed from 10_000 to 2_500 between two runs.
        GameData faster = Fx.Data with
        {
            Economy = Fx.Data.Economy with { Conversion = Fx.Data.Economy.Conversion with { TokensPerUnit = 2_500 } },
        };
        SaveModel save = Fx.Save(7);
        save.Economy.TokenRemainder = 0;
        using var rig = new EngineRig(save, faster);
        rig.Engine.Tick(Fx.T0, 0);
        Assert.Equal(7, rig.Save.Economy.Balance);

        Open(rig, "A", Fx.T0 + Fx.Sec);
        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), 10_000);

        Assert.Equal(7 + 4, rig.Save.Economy.Balance);
    }

    [Fact]
    public void SubAgentTokens_AreCreditedToTheSessionCharacter()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Event(rig, "SubagentStart", "A", Fx.T0 + (2 * Fx.Sec), aid: "a1");

        Tokens(rig, "A", Fx.T0 + (3 * Fx.Sec), 2 * PerUnit, aid: "a1");
        Tokens(rig, "A", Fx.T0 + (4 * Fx.Sec), PerUnit);

        Assert.Equal(3, rig.Save.Economy.Balance);
    }

    [Fact]
    public void NullSession_MainAndSubAgentTokens_GiveNoCurrencyNoHoldNoXp_ThroughStopAndSessionEnd()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Open(rig, "B", Fx.T0 + (2 * Fx.Sec), CwdB);
        Assert.Null(rig.Engine.State.Assignments["B"].CharId);
        Event(rig, "SubagentStart", "B", Fx.T0 + (3 * Fx.Sec), aid: "b1");

        rig.Engine.Ingest(Fx.Batch(deltas: new[]
        {
            Fx.Delta("B", Fx.T0 + (4 * Fx.Sec), 50 * PerUnit),
            Fx.Delta("B", Fx.T0 + (5 * Fx.Sec), 50 * PerUnit, aid: "b1"),
        }));
        long stop = Fx.T0 + (10 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("Stop", "B", stop) }, pollStart: stop + Fx.G));
        Event(rig, "SessionEnd", "B", stop + Fx.Min);

        Assert.Equal(0, rig.Save.Economy.Balance);
        Assert.Equal(0, rig.Save.Economy.TokenRemainder);
        Assert.Equal(0, rig.Engine.PendingDeltaCount);
        Assert.Equal(0, rig.Save.Characters["hatsune_miku"].Xp);
    }

    [Fact]
    public void MessagesOfAClosedSession_ReadLate_AreCreditedUpToTheCloseTime_NeverXp_NotAfterIt()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        long closeAt = Fx.T0 + Fx.Min;
        Event(rig, "SessionEnd", "A", closeAt);
        Assert.False(rig.Engine.State.Assignments.ContainsKey("A"));
        double xpBefore = rig.Save.Characters["hatsune_miku"].Xp;

        Tokens(rig, "A", closeAt - Fx.Sec, PerUnit);
        Tokens(rig, "A", closeAt, PerUnit);
        Assert.Equal(2, rig.Save.Economy.Balance);

        Tokens(rig, "A", closeAt + 1, 5 * PerUnit);

        Assert.Equal(2, rig.Save.Economy.Balance);
        Assert.Equal(xpBefore, rig.Save.Characters["hatsune_miku"].Xp);
    }

    [Fact]
    public void LargeBalance_KeepsGrowingExactly_NoLimitBelowLongMax()
    {
        using EngineRig rig = Rig(balance: 4_000_000_000_000_000_000L);
        Open(rig, "A", Fx.T0 + Fx.Sec);

        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), 3 * PerUnit);

        Assert.Equal(4_000_000_000_000_000_003L, rig.Save.Economy.Balance);
    }

    [Fact]
    public void BalanceNearLongMax_SaturatesWithoutWrappingNegative_RemainderStaysInRange()
    {
        using EngineRig rig = Rig(balance: long.MaxValue - 2);
        Open(rig, "A", Fx.T0 + Fx.Sec);

        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), 10 * PerUnit);
        Assert.Equal(long.MaxValue, rig.Save.Economy.Balance);

        Tokens(rig, "A", Fx.T0 + (3 * Fx.Sec), long.MaxValue);
        Tokens(rig, "A", Fx.T0 + (4 * Fx.Sec), long.MaxValue);

        Assert.Equal(long.MaxValue, rig.Save.Economy.Balance);
        Assert.InRange(rig.Save.Economy.TokenRemainder, 0, PerUnit - 1);
    }

    [Fact]
    public void ZeroAndNegativeTotals_ChangeNothing_NotBalanceNotRemainderNotXp()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);

        rig.Engine.Ingest(Fx.Batch(deltas: new[]
        {
            Fx.Delta("A", Fx.T0 + (2 * Fx.Sec), 0),
            Fx.Delta("A", Fx.T0 + (3 * Fx.Sec), -500),
        }));
        long stop = Fx.T0 + (5 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("Stop", "A", stop) }, pollStart: stop + Fx.G));

        Assert.Equal(0, rig.Save.Economy.Balance);
        Assert.Equal(0, rig.Save.Economy.TokenRemainder);
        Assert.Equal(0, rig.Save.Characters["hatsune_miku"].Xp);
    }

    [Fact]
    public void SplitIntoManyDeltas_GivesTheSameBalanceAndRemainderAsOneDelta()
    {
        using EngineRig one = Rig();
        using EngineRig many = Rig();
        Open(one, "A", Fx.T0 + Fx.Sec);
        Open(many, "A", Fx.T0 + Fx.Sec);
        long total = (7 * PerUnit) + 4_321;

        Tokens(one, "A", Fx.T0 + (2 * Fx.Sec), total);
        long left = total;
        int i = 0;
        while (left > 0)
        {
            long part = Math.Min(left, 977 + (i * 131));
            Tokens(many, "A", Fx.T0 + ((3 + i) * Fx.Sec), part);
            left -= part;
            i++;
        }

        Assert.Equal(one.Save.Economy.Balance, many.Save.Economy.Balance);
        Assert.Equal(one.Save.Economy.TokenRemainder, many.Save.Economy.TokenRemainder);
    }

    [Fact]
    public void InterleavedTokensAndPurchases_NeverGoNegative_AndBalanceEqualsCreditedMinusSpent()
    {
        using EngineRig rig = Rig(balance: 100);
        Open(rig, "A", Fx.T0 + Fx.Sec);
        var random = new Random(20261109);
        string[] items = Fx.Data.Items.Items.Select(i => i.Id).ToArray();
        long credited = 100;
        long spent = 0;
        long ts = Fx.T0 + (2 * Fx.Sec);
        long remainder = 0;
        for (int step = 0; step < 300; step++)
        {
            ts += Fx.Sec;
            if (random.Next(3) == 0)
            {
                long tokens = random.Next(1, 40_000);
                Tokens(rig, "A", ts, tokens);
                long pool = remainder + tokens;
                credited += pool / PerUnit;
                remainder = pool % PerUnit;
            }
            else
            {
                string item = items[random.Next(items.Length)];
                int qty = random.Next(1, 4);
                long before = rig.Save.Economy.Balance;
                TxResult result = rig.Engine.Command(new Command(CommandKinds.BuyItem, TargetId: item, Quantity: qty));
                if (result.Ok)
                {
                    spent += result.Cost;
                    Assert.Equal(before - result.Cost, rig.Save.Economy.Balance);
                }
                else
                {
                    Assert.Equal(before, rig.Save.Economy.Balance);
                }
            }

            Assert.True(rig.Save.Economy.Balance >= 0, "negative balance at step " + step);
            Assert.Equal(credited - spent, rig.Save.Economy.Balance);
        }
    }

    [Fact]
    public void PurchaseOfExactlyTheBalance_LeavesZero_OneShortIsRefusedUnchanged()
    {
        using EngineRig rig = Rig();
        long price = Fx.Data.Items.Items.Single(i => i.Id == "negi").Price;
        rig.Save.Economy.Balance = price - 1;

        TxResult refused = rig.Engine.Command(new Command(CommandKinds.BuyItem, TargetId: "negi"));
        Assert.False(refused.Ok);
        Assert.Equal(price - 1, rig.Save.Economy.Balance);

        rig.Save.Economy.Balance = price;
        TxResult ok = rig.Engine.Command(new Command(CommandKinds.BuyItem, TargetId: "negi"));
        Assert.True(ok.Ok);
        Assert.Equal(0, rig.Save.Economy.Balance);

        TxResult again = rig.Engine.Command(new Command(CommandKinds.BuyItem, TargetId: "negi"));
        Assert.False(again.Ok);
        Assert.Equal(0, rig.Save.Economy.Balance);
    }

    [Fact]
    public void CurrencyDisplayStrings_AreDefinedInTheStringsDataFile()
    {
        // The UI binds currency.name / currency.format (App.Tests / G4 for the binding); here: both keys exist in data and the
        // format keeps its placeholder, so a data edit changes the display without code.
        Assert.False(string.IsNullOrWhiteSpace(Fx.Str("currency.name")));
        Assert.Contains("{amount}", Fx.Str("currency.format"), StringComparison.Ordinal);
    }
}
