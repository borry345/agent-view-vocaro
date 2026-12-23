using System;
using System.Linq;
using System.Reflection;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G1 tester, F12: turn xp through Engine.Ingest / Tick. CharacterSim.TurnXp (log2 and cap) and the null-to-real cut already have
/// tests in CharacterSimTests / EngineTests; this file adds only what the acceptance criteria still leave open at engine level:
/// the cap boundary through a real turn, one cap per turn with sub-agents, per-turn caps, the "?"/"!" discard paths, settlement
/// by SessionEnd, repeated and zero-token Stops, the stop-timestamp boundary and the absence of xp side effects or xp UI.
/// Cap value: economy.json xp_turn_cap (read from Fx.Data).
/// </summary>
public sealed class F12_XpTests
{
    private const string CwdA = @"C:\g1\alpha";
    private const string CwdB = @"C:\g1\beta";

    private static double Cap => Fx.Data.Economy.XpTurnCap;

    private static EngineRig Rig(params string[] roster)
    {
        var rig = new EngineRig(Fx.Save(0, roster));
        rig.Engine.Tick(Fx.T0, 0);
        return rig;
    }

    private static void Open(EngineRig rig, string sid, long ts, string cwd = CwdA) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("UserPromptSubmit", sid, ts, cwd: cwd) }));

    private static void Event(EngineRig rig, string ev, string sid, long ts, string? aid = null, string? tool = null) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev(ev, sid, ts, aid, tool) }));

    private static void Tokens(EngineRig rig, string sid, long ts, long total, string? aid = null) =>
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta(sid, ts, total, aid) }));

    private static void StopAndSettle(EngineRig rig, string sid, long stop) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("Stop", sid, stop) }, pollStart: stop + Fx.G));

    private static double Xp(EngineRig rig, string charId) => rig.Save.Characters[charId].Xp;

    private static double Expected(long tokens) => Math.Min(Math.Log2(1d + tokens), Cap);

    [Theory]
    [InlineData(1L)]
    [InlineData(1_023L)]
    [InlineData(1_048_574L)]
    [InlineData(1_048_575L)]
    [InlineData(1_048_576L)]
    [InlineData(2_000_000_000L)]
    public void OneTurn_AddsLog2OfOnePlusTokens_CappedAtTheDataFileValue(long tokens)
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), tokens);

        StopAndSettle(rig, "A", Fx.T0 + (5 * Fx.Sec));

        Assert.Equal(Expected(tokens), Xp(rig, "hatsune_miku"), 9);
        Assert.True(Xp(rig, "hatsune_miku") <= Cap);
        if (tokens >= 1_048_575)
        {
            Assert.Equal(Cap, Xp(rig, "hatsune_miku"), 9);
        }
        else
        {
            Assert.True(Xp(rig, "hatsune_miku") < Cap);
        }
    }

    [Fact]
    public void SubAgentAndMainTokens_ShareOneTurn_LogOfTheSum_NotTheSumOfLogs()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Event(rig, "SubagentStart", "A", Fx.T0 + (2 * Fx.Sec), aid: "a1");
        Event(rig, "SubagentStart", "A", Fx.T0 + (3 * Fx.Sec), aid: "a2");
        Tokens(rig, "A", Fx.T0 + (4 * Fx.Sec), 100_000);
        Tokens(rig, "A", Fx.T0 + (5 * Fx.Sec), 100_000, aid: "a1");
        Tokens(rig, "A", Fx.T0 + (6 * Fx.Sec), 100_000, aid: "a2");
        // F1 5단계 (TA1-35): a Stop is held while sub-agents live, so they finish before the turn's Stop.
        Event(rig, "SubagentStop", "A", Fx.T0 + (7 * Fx.Sec), aid: "a1");
        Event(rig, "SubagentStop", "A", Fx.T0 + (8 * Fx.Sec), aid: "a2");

        StopAndSettle(rig, "A", Fx.T0 + (10 * Fx.Sec));

        Assert.Equal(Math.Log2(1 + 300_000), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void SubAgentTokens_PastTheCap_AreCappedOnceForTheTurn()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Event(rig, "SubagentStart", "A", Fx.T0 + (2 * Fx.Sec), aid: "a1");
        Event(rig, "SubagentStart", "A", Fx.T0 + (3 * Fx.Sec), aid: "a2");
        Tokens(rig, "A", Fx.T0 + (4 * Fx.Sec), 600_000);
        Tokens(rig, "A", Fx.T0 + (5 * Fx.Sec), 600_000, aid: "a1");
        Tokens(rig, "A", Fx.T0 + (6 * Fx.Sec), 600_000, aid: "a2");
        Event(rig, "SubagentStop", "A", Fx.T0 + (7 * Fx.Sec), aid: "a1");
        Event(rig, "SubagentStop", "A", Fx.T0 + (8 * Fx.Sec), aid: "a2");

        StopAndSettle(rig, "A", Fx.T0 + (10 * Fx.Sec));

        Assert.Equal(Cap, Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void TwoTurns_EachGetTheirOwnCap()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), 2_000_000);
        long s1 = Fx.T0 + (5 * Fx.Sec);
        StopAndSettle(rig, "A", s1);
        Assert.Equal(Cap, Xp(rig, "hatsune_miku"), 9);

        Event(rig, "UserPromptSubmit", "A", s1 + (10 * Fx.Sec));
        Tokens(rig, "A", s1 + (11 * Fx.Sec), 2_000_000);
        StopAndSettle(rig, "A", s1 + (20 * Fx.Sec));

        Assert.Equal(2 * Cap, Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void TotalXp_IsStoredPerCharacter()
    {
        using EngineRig rig = Rig("hatsune_miku", "kagamine_rin");
        Open(rig, "A", Fx.T0 + Fx.Sec, CwdA);
        Open(rig, "B", Fx.T0 + (2 * Fx.Sec), CwdB);
        Assert.Equal("hatsune_miku", rig.Engine.State.Assignments["A"].CharId);
        Assert.Equal("kagamine_rin", rig.Engine.State.Assignments["B"].CharId);
        Tokens(rig, "A", Fx.T0 + (3 * Fx.Sec), 1_000);
        Tokens(rig, "B", Fx.T0 + (4 * Fx.Sec), 5_000);

        StopAndSettle(rig, "A", Fx.T0 + (10 * Fx.Sec));
        StopAndSettle(rig, "B", Fx.T0 + (11 * Fx.Sec));

        Assert.Equal(Math.Log2(1_001), Xp(rig, "hatsune_miku"), 9);
        Assert.Equal(Math.Log2(5_001), Xp(rig, "kagamine_rin"), 9);
    }

    [Fact]
    public void XpIsKeptInTheSave_ANewEngineOverTheSameSave_KeepsAndKeepsAdding()
    {
        SaveModel save = Fx.Save();
        using (var first = new EngineRig(save))
        {
            first.Engine.Tick(Fx.T0, 0);
            Open(first, "A", Fx.T0 + Fx.Sec);
            Tokens(first, "A", Fx.T0 + (2 * Fx.Sec), 1_000);
            StopAndSettle(first, "A", Fx.T0 + (5 * Fx.Sec));
        }

        using var second = new EngineRig(save);
        second.Engine.Tick(Fx.T0 + Fx.Hour, 0);
        Assert.Equal(Math.Log2(1_001), Xp(second, "hatsune_miku"), 9);

        Open(second, "B", Fx.T0 + Fx.Hour + Fx.Sec);
        Tokens(second, "B", Fx.T0 + Fx.Hour + (2 * Fx.Sec), 3_000);
        StopAndSettle(second, "B", Fx.T0 + Fx.Hour + (5 * Fx.Sec));

        Assert.Equal(Math.Log2(1_001) + Math.Log2(3_001), Xp(second, "hatsune_miku"), 9);
    }

    // ---- unfinished turns in "?" and "!" ----

    [Fact]
    public void WhileAsking_NoXp_EvenAfterLongPolls_ThenTheTurnEndsAndAllTokensCountOnce()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 4_000);
        rig.Engine.Ingest(Fx.Batch(signals: new[] { new TranscriptSignal("A", null, t0 + (2 * Fx.Sec), SignalKind.AskOpen, "q1") }));
        Assert.Equal(UnitState.Asking, rig.Engine.Snapshot().Sessions.Single().MainState);
        Tokens(rig, "A", t0 + (10 * Fx.Sec), 1_000);

        rig.Engine.Ingest(Fx.Batch(pollStart: t0 + Fx.Hour));
        rig.Engine.Tick(t0 + (30 * Fx.Min), 1);
        Assert.Equal(0, Xp(rig, "hatsune_miku"));

        rig.Engine.Ingest(Fx.Batch(signals: new[] { new TranscriptSignal("A", null, t0 + Fx.Min, SignalKind.AskClose, "q1") }));
        StopAndSettle(rig, "A", t0 + (2 * Fx.Min));

        Assert.Equal(Math.Log2(1 + 5_000), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void AbandonedAsking_ClosedAtT_PaysCurrencyOnly_NoXp()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 25_000);
        rig.Engine.Ingest(Fx.Batch(signals: new[] { new TranscriptSignal("A", null, t0 + (2 * Fx.Sec), SignalKind.AskOpen, "q1") }));

        rig.Engine.Tick(t0 + (2 * Fx.Sec) + Fx.T, 1);

        Assert.False(rig.Engine.State.Assignments.ContainsKey("A"));
        Assert.Equal(0, Xp(rig, "hatsune_miku"));
        Assert.Equal(25_000 / Fx.Data.Economy.Conversion.TokensPerUnit, rig.Save.Economy.Balance);
    }

    [Fact]
    public void SessionEndWhileWaitingForPermission_DiscardsTheTurn_CurrencyKept()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 30_000);
        Event(rig, "PermissionRequest", "A", t0 + (2 * Fx.Sec), tool: "Bash");

        Event(rig, "SessionEnd", "A", t0 + Fx.Min);

        Assert.False(rig.Engine.State.Assignments.ContainsKey("A"));
        Assert.Equal(0, Xp(rig, "hatsune_miku"));
        Assert.Equal(30_000 / Fx.Data.Economy.Conversion.TokensPerUnit, rig.Save.Economy.Balance);
    }

    [Fact]
    public void PermissionGranted_ThenStop_CountsTheWholeTurn()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 2_000);
        Event(rig, "PermissionRequest", "A", t0 + (2 * Fx.Sec), tool: "Bash");
        Event(rig, "PostToolUse", "A", t0 + (4 * Fx.Sec), tool: "Bash");
        Tokens(rig, "A", t0 + (5 * Fx.Sec), 1_000);

        StopAndSettle(rig, "A", t0 + (10 * Fx.Sec));

        Assert.Equal(Math.Log2(3_001), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void PermissionDeniedByStop_ClearsThePermission_AndTheTurnIsSettledAsFinished()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 2_000);
        Event(rig, "PermissionRequest", "A", t0 + (2 * Fx.Sec), tool: "Bash");

        StopAndSettle(rig, "A", t0 + (10 * Fx.Sec));

        Assert.Equal(UnitState.Humming, rig.Engine.Snapshot().Sessions.Single().MainState);
        Assert.Equal(Math.Log2(2_001), Xp(rig, "hatsune_miku"), 9);
    }

    // ---- settlement at off duty ----

    [Fact]
    public void StopThenThresholdClose_WithNoLaterBatch_SettlesTheTurnExactlyOnce()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        long stop = t0 + (10 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(
            events: new[] { Fx.Ev("Stop", "A", stop) },
            deltas: new[] { Fx.Delta("A", stop - Fx.Sec, 7_000) }));
        Assert.Equal(0, Xp(rig, "hatsune_miku"));

        rig.Engine.Tick(stop + Fx.T, 1);

        Assert.False(rig.Engine.State.Assignments.ContainsKey("A"));
        Assert.Equal(Math.Log2(7_001), Xp(rig, "hatsune_miku"), 9);
        rig.Engine.Tick(stop + Fx.T + Fx.Hour, 2);
        Assert.Equal(Math.Log2(7_001), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void TurnClosedByStop_ThenNextTurnUnfinished_SessionEnd_SettlesBothAsTwoTurns()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 1_000);
        long stop = t0 + (5 * Fx.Sec);
        StopAndSettle(rig, "A", stop);

        Event(rig, "UserPromptSubmit", "A", stop + (10 * Fx.Sec));
        Tokens(rig, "A", stop + (11 * Fx.Sec), 3_000);
        Event(rig, "SessionEnd", "A", stop + Fx.Min);

        Assert.Equal(Math.Log2(1_001) + Math.Log2(3_001), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void StopTimestamp_BelongsToTheClosingTurn_OneMillisecondLaterToTheNext()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        long stop = t0 + (10 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(
            events: new[] { Fx.Ev("Stop", "A", stop) },
            deltas: new[] { Fx.Delta("A", stop - 1, 1_000), Fx.Delta("A", stop, 2_000), Fx.Delta("A", stop + 1, 4_000) },
            pollStart: stop + Fx.G));
        Assert.Equal(Math.Log2(3_001), Xp(rig, "hatsune_miku"), 9);

        Event(rig, "UserPromptSubmit", "A", stop + (10 * Fx.Sec));
        StopAndSettle(rig, "A", stop + (20 * Fx.Sec));

        Assert.Equal(Math.Log2(3_001) + Math.Log2(4_001), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void RepeatedStopSameTimestamp_AndStopWithoutTokens_AddNothingExtra()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Tokens(rig, "A", t0 + Fx.Sec, 1_000);
        long stop = t0 + (5 * Fx.Sec);
        StopAndSettle(rig, "A", stop);
        double once = Xp(rig, "hatsune_miku");

        StopAndSettle(rig, "A", stop);
        rig.Engine.Ingest(Fx.Batch(pollStart: stop + Fx.Hour));
        rig.Engine.Tick(stop + Fx.Min, 1);

        Assert.Equal(Math.Log2(1_001), once, 9);
        Assert.Equal(once, Xp(rig, "hatsune_miku"));
    }

    [Fact]
    public void ZeroTokenTurn_StopAndSessionEnd_GiveExactlyZeroXp()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        StopAndSettle(rig, "A", t0 + (5 * Fx.Sec));
        Event(rig, "SessionEnd", "A", t0 + Fx.Min);

        Assert.Equal(0d, Xp(rig, "hatsune_miku"));
    }

    // ---- null character ----

    [Fact]
    public void NullSessionTurns_NeverAddXp_ToAnyCharacter()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Open(rig, "B", Fx.T0 + (2 * Fx.Sec), CwdB);
        Tokens(rig, "B", Fx.T0 + (3 * Fx.Sec), 500_000);
        long stop = Fx.T0 + (10 * Fx.Sec);
        StopAndSettle(rig, "B", stop);
        Event(rig, "SessionEnd", "B", stop + Fx.Min);

        Assert.All(rig.Save.Characters.Values, c => Assert.Equal(0d, c.Xp));
    }

    // ---- xp has no other effect and no UI ----

    [Fact]
    public void SettlingAXpTurn_ChangesNeitherMoodNorAffectionNorTheCurrencyBeyondTokenConversion()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Tokens(rig, "A", Fx.T0 + (2 * Fx.Sec), 1_048_575);
        SaveCharacterState miku = rig.Save.Characters["hatsune_miku"];
        double mood = miku.Mood;
        double affection = miku.Affection;
        long balance = rig.Save.Economy.Balance;
        long remainder = rig.Save.Economy.TokenRemainder;

        StopAndSettle(rig, "A", Fx.T0 + (5 * Fx.Sec));

        Assert.Equal(Cap, miku.Xp, 9);
        Assert.Equal(mood, miku.Mood);
        Assert.Equal(affection, miku.Affection);
        Assert.Equal(balance, rig.Save.Economy.Balance);
        Assert.Equal(remainder, rig.Save.Economy.TokenRemainder);
    }

    [Fact]
    public void NoCommandSpendsOrAllocatesXp()
    {
        string[] kinds = typeof(CommandKinds).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!).ToArray();
        string[] forbidden = { "xp", "skill", "mastery", "allocate", "spend", "column", "level" };
        Assert.All(kinds, k => Assert.DoesNotContain(forbidden, f => k.Contains(f, StringComparison.OrdinalIgnoreCase)));

        using EngineRig rig = Rig();
        rig.Save.Characters["hatsune_miku"].Xp = 12.5;
        foreach (string probe in new[] { "spend_xp", "allocate_xp", "level_up" })
        {
            TxResult result = rig.Engine.Command(new Command(probe, CharId: "hatsune_miku"));
            Assert.False(result.Ok, probe);
        }

        Assert.Equal(12.5, rig.Save.Characters["hatsune_miku"].Xp);
    }
}
