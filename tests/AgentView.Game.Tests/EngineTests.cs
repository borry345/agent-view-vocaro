using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Assign;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class EngineTests
{
    private const string CwdA = @"C:\work\alpha";
    private const string CwdB = @"C:\work\beta";

    private static EngineRig Rig(long balance = 0, params string[] roster)
    {
        var rig = new EngineRig(Fx.Save(balance, roster));
        rig.Engine.Tick(Fx.T0, 0);
        return rig;
    }

    private static void Open(EngineRig rig, string sid, long ts, string cwd = CwdA) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("UserPromptSubmit", sid, ts, cwd: cwd) }));

    private static void Event(EngineRig rig, string ev, string sid, long ts, string? aid = null, string? tool = null) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev(ev, sid, ts, aid, tool) }));

    private static double Xp(EngineRig rig, string charId) => rig.Save.Characters[charId].Xp;

    [Fact]
    public void Opened_AssignsRealCharacter_LinkAndSessionStart()
    {
        using EngineRig rig = Rig();

        Open(rig, "A", Fx.T0 + Fx.Sec);

        Assignment a = rig.Engine.State.Assignments["A"];
        Assert.Equal("hatsune_miku", a.CharId);
        Assert.Null(a.CutAtMs);
        SessionLink link = rig.Save.SessionLinks["A"];
        Assert.True(link.StartRecorded);
        Assert.False(link.FirstWaitRecorded);
        Assert.Equal(FolderKeys.CwdKey(CwdA), link.CwdKey);
        Assert.Equal(new[] { "session_start" }, rig.ChronicleTypes());
    }

    [Fact]
    public void NullSession_NoChronicle_NoCurrency_RegularsUnchanged_TA11_2_TA2_3_TA2_5()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Open(rig, "B", Fx.T0 + (2 * Fx.Sec), CwdB);

        Assert.Null(rig.Engine.State.Assignments["B"].CharId);
        Assert.Contains(rig.Save.NullSessions, n => n.Sid == "B" && n.Cwd == CwdB);

        Event(rig, "PermissionRequest", "B", Fx.T0 + (3 * Fx.Sec), tool: "Bash");
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("B", Fx.T0 + (4 * Fx.Sec), 90_000) }));
        Event(rig, "SessionEnd", "B", Fx.T0 + (5 * Fx.Sec));

        Assert.Equal(0, rig.Save.Economy.Balance);
        Assert.Equal(new[] { "session_start" }, rig.ChronicleTypes());
        Assert.DoesNotContain(rig.Save.NullSessions, n => n.Sid == "B");
        Assert.False(rig.Save.FolderRegulars.ContainsKey(FolderKeys.CwdKey(CwdB)));
        Assert.Equal(0, rig.Engine.PendingDeltaCount);
    }

    [Fact]
    public void NullToRealOnRecruit_OnlyPostCutMessagesCount_OneTurnXp_TA12_5_TA5_3()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Open(rig, "B", Fx.T0 + (2 * Fx.Sec), CwdB);
        rig.Engine.Ingest(Fx.Batch(deltas: new[]
        {
            Fx.Delta("B", Fx.T0 + (3 * Fx.Sec), 30_000),
            Fx.Delta("B", Fx.T0 + (4 * Fx.Sec), 30_000),
        }));
        Assert.Equal(0, rig.Save.Economy.Balance);

        long tr = Fx.T0 + (10 * Fx.Sec);
        rig.Engine.Tick(tr, 10 * Fx.Sec);
        TxResult recruit = rig.Engine.Command(new Command("recruit", TargetId: "kagamine_rin"));

        Assert.True(recruit.Ok);
        Assignment b = rig.Engine.State.Assignments["B"];
        Assert.Equal("kagamine_rin", b.CharId);
        Assert.Equal(tr, b.CutAtMs);
        Assert.Equal(tr, rig.Save.SessionLinks["B"].CutAt);
        Assert.Empty(rig.Save.NullSessions);

        rig.Engine.Ingest(Fx.Batch(deltas: new[]
        {
            Fx.Delta("B", tr - 1, 50_000),
            Fx.Delta("B", tr, 10_000),
            Fx.Delta("B", tr + Fx.Sec, 20_000),
            Fx.Delta("B", tr + (2 * Fx.Sec), 15_000),
        }));
        Assert.Equal(4, rig.Save.Economy.Balance);
        Assert.Equal(5_000, rig.Save.Economy.TokenRemainder);

        long stop = tr + (5 * Fx.Sec);
        Event(rig, "Stop", "B", stop);
        rig.Engine.Ingest(Fx.Batch(pollStart: stop + Fx.G));

        Assert.Equal(Math.Log2(1 + 45_000), Xp(rig, "kagamine_rin"), 9);
        Assert.Equal(0, Xp(rig, "hatsune_miku"));
        Assert.Equal(new[] { "session_start", "recruit", "session_start" }, rig.ChronicleTypes());
    }

    [Fact]
    public void LateDeltaBeforeStopJoinsClosingTurn_LaterDeltaGoesToNextTurn_TA12_2()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", t0 + Fx.Sec, 1_000) }));

        long s = t0 + (10 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("Stop", "A", s) }, pollStart: s + Fx.Sec));
        rig.Engine.Ingest(Fx.Batch(deltas: new[]
        {
            Fx.Delta("A", s - Fx.Sec, 3_000),
            Fx.Delta("A", s + Fx.Sec, 500),
        }, pollStart: s + (2 * Fx.Sec)));
        Assert.Equal(0, Xp(rig, "hatsune_miku"));

        rig.Engine.Ingest(Fx.Batch(pollStart: s + Fx.G));
        Assert.Equal(Math.Log2(1 + 4_000), Xp(rig, "hatsune_miku"), 9);

        Open(rig, "A", s + (10 * Fx.Sec));
        long s2 = s + (20 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("Stop", "A", s2) }, pollStart: s2 + Fx.G));
        Assert.Equal(Math.Log2(1 + 4_000) + Math.Log2(1 + 500), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void SubAgentAndMainTokens_OneTurnOneLog_TA12_3()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Event(rig, "SubagentStart", "A", t0 + Fx.Sec, aid: "a1");
        rig.Engine.Ingest(Fx.Batch(deltas: new[]
        {
            Fx.Delta("A", t0 + (2 * Fx.Sec), 1_000),
            Fx.Delta("A", t0 + (3 * Fx.Sec), 3_000, aid: "a1"),
        }));

        // F1 5단계 (TA1-35): the Stop is held while a sub-agent lives, so it finishes first.
        Event(rig, "SubagentStop", "A", t0 + (4 * Fx.Sec), aid: "a1");
        long s = t0 + (5 * Fx.Sec);
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("Stop", "A", s) }, pollStart: s + Fx.G));

        Assert.Equal(Math.Log2(1 + 4_000), Xp(rig, "hatsune_miku"), 9);
    }

    [Fact]
    public void SessionEndWithoutStop_SettlesOnce_PermissionThresholdClose_Discards_TA12_4()
    {
        using EngineRig rig = Rig(0, "hatsune_miku", "kagamine_rin");
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        Open(rig, "B", t0 + (3 * Fx.Sec), CwdB);
        Assert.Equal("kagamine_rin", rig.Engine.State.Assignments["B"].CharId);
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", t0 + Fx.Sec, 7_000) }));
        Event(rig, "SessionEnd", "A", t0 + (2 * Fx.Sec));
        Assert.Equal(Math.Log2(1 + 7_000), Xp(rig, "hatsune_miku"), 9);

        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("B", t0 + (4 * Fx.Sec), 20_000) }));
        long permissionAt = t0 + (5 * Fx.Sec);
        Event(rig, "PermissionRequest", "B", permissionAt, tool: "Bash");
        rig.Engine.Tick(permissionAt + Fx.T, 1);

        Assert.False(rig.Engine.State.Assignments.ContainsKey("B"));
        Assert.Equal(0, Xp(rig, "kagamine_rin"));
        Assert.Equal(2, rig.Save.Economy.Balance);
    }

    [Fact]
    public void DeltaBeforeOpen_HeldThenAppliedOnce_TA1_13()
    {
        using EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("X", t0 + Fx.Sec, 10_000, aid: "a1") }));

        Assert.Equal(1, rig.Engine.PendingDeltaCount);
        Assert.Equal(0, rig.Save.Economy.Balance);

        Open(rig, "X", t0);
        Assert.Equal(0, rig.Engine.PendingDeltaCount);
        Assert.Equal(1, rig.Save.Economy.Balance);

        rig.Engine.Ingest(Fx.Batch(pollStart: t0 + (5 * Fx.Sec)));
        Assert.Equal(1, rig.Save.Economy.Balance);
    }

    [Fact]
    public void HeldDeltas_ExpireAfterT()
    {
        using EngineRig rig = Rig();
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("X", Fx.T0, 10_000) }));

        rig.Engine.Tick(Fx.T0 + Fx.T - 1, 1);
        Assert.Equal(1, rig.Engine.PendingDeltaCount);
        rig.Engine.Tick(Fx.T0 + Fx.T, 2);
        Assert.Equal(0, rig.Engine.PendingDeltaCount);
    }

    [Fact]
    public void SubAgentFileFirst_ParentOpensInSameBatch_NoHoldLeft_TA1_17()
    {
        using EngineRig rig = Rig();
        long ts = Fx.T0 + Fx.Sec;

        Event(rig, "SessionStart", "P", ts - 1);
        rig.Engine.Ingest(Fx.Batch(
            deltas: new[] { Fx.Delta("P", ts, 20_000, aid: "a1") },
            signals: new[] { Fx.Sig(SignalKind.Activity, "P", ts, aid: "a1") },
            cwdSeen: new Dictionary<string, string> { ["P"] = CwdA }));

        Assert.Equal("hatsune_miku", rig.Engine.State.Assignments["P"].CharId);
        Assert.Equal(0, rig.Engine.PendingDeltaCount);
        Assert.Equal(2, rig.Save.Economy.Balance);
        Assert.Equal(FolderKeys.CwdKey(CwdA), rig.Save.SessionLinks["P"].CwdKey);
    }

    [Fact]
    public void ReplacedThenClosed_SetsFolderRegular_TA2_5()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Open(rig, "B", Fx.T0 + (2 * Fx.Sec), CwdB);
        Assert.Null(rig.Engine.State.Assignments["B"].CharId);

        Event(rig, "SessionEnd", "A", Fx.T0 + (3 * Fx.Sec));
        Assert.Equal("hatsune_miku", rig.Engine.State.Assignments["B"].CharId);
        Event(rig, "SessionEnd", "B", Fx.T0 + (4 * Fx.Sec));

        Assert.Equal("hatsune_miku", rig.Save.FolderRegulars[FolderKeys.CwdKey(CwdB)]);
        Assert.Equal("hatsune_miku", rig.Save.FolderRegulars[FolderKeys.CwdKey(CwdA)]);
    }

    [Fact]
    public void ReopenedSession_NewRound_FirstWaitAgain_TA2_6()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Event(rig, "PermissionRequest", "A", Fx.T0 + (2 * Fx.Sec), tool: "Bash");
        Event(rig, "PostToolUse", "A", Fx.T0 + (3 * Fx.Sec), tool: "Bash");
        Event(rig, "PermissionRequest", "A", Fx.T0 + (4 * Fx.Sec), tool: "Bash");
        Event(rig, "SessionEnd", "A", Fx.T0 + (5 * Fx.Sec));
        int firstSeq = rig.Save.SessionLinks["A"].AssignSeq;

        Open(rig, "A", Fx.T0 + (6 * Fx.Sec));
        SessionLink link = rig.Save.SessionLinks["A"];
        Assert.Equal(firstSeq + 1, link.AssignSeq);
        Assert.False(link.FirstWaitRecorded);
        Event(rig, "PermissionRequest", "A", Fx.T0 + (7 * Fx.Sec), tool: "Bash");

        Assert.True(rig.Save.SessionLinks["A"].FirstWaitRecorded);
        Assert.Equal(new[] { "session_start", "first_wait", "session_end", "session_start", "first_wait" }, rig.ChronicleTypes());
    }

    [Fact]
    public void OffDutyLive_GivesBonus_LinkKeptUntilOverlayPlusT()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        long end = Fx.T0 + (2 * Fx.Sec);
        Event(rig, "SessionEnd", "A", end);

        Assert.Equal(53, rig.Save.Characters["hatsune_miku"].Mood, 9);
        long keep = (10 + 180) * Fx.Min;
        rig.Engine.Tick(end + keep - 1, 1);
        Assert.True(rig.Save.SessionLinks.ContainsKey("A"));
        rig.Engine.Tick(end + keep, 2);
        Assert.False(rig.Save.SessionLinks.ContainsKey("A"));
    }

    [Fact]
    public void Upgrade_ThroughEngine_ChronicleOnce_TA6_1()
    {
        using EngineRig rig = Rig(3_000);
        long duration = 120 * Fx.Min;

        Assert.True(rig.Engine.Command(new Command("start_upgrade")).Ok);
        Assert.Equal("dorm.busy", rig.Engine.Command(new Command("start_upgrade")).ReasonKey);
        rig.Engine.Tick(Fx.T0 + duration - 1, 1);
        Assert.Equal(1, rig.Save.Dorm.Grade);
        rig.Engine.Tick(Fx.T0 + duration, 2);
        rig.Engine.Tick(Fx.T0 + duration + 1, 3);

        Assert.Equal(2, rig.Save.Dorm.Grade);
        JsonElement line = Fx.Lines(rig.ChroniclePath).Single();
        Assert.Equal("dorm_upgrade", line.GetProperty("type").GetString());
        Assert.Equal(Fx.T0 + duration, line.GetProperty("ts").GetInt64());
        Assert.Equal(2, line.GetProperty("params").GetProperty("grade").GetInt32());
    }

    [Fact]
    public void GapTick_NoSimTime_WallRulesContinue_TA18_5()
    {
        using EngineRig rig = Rig(3_000);
        rig.Engine.Command(new Command("start_upgrade"));
        rig.Engine.Tick(Fx.T0 + Fx.Sec, Fx.Sec);
        Assert.Equal(Fx.Sec, rig.Save.SimClockMs);
        double mood = rig.Save.Characters["hatsune_miku"].Mood;
        double affection = rig.Save.Characters["hatsune_miku"].Affection;

        long later = Fx.T0 + (13 * Fx.Hour);
        rig.Engine.Tick(later, Fx.Sec + (181 * Fx.Sec));

        Assert.Equal(Fx.Sec, rig.Save.SimClockMs);
        Assert.Equal(2, rig.Save.LastGameDay);
        Assert.Equal(2, rig.Save.Dorm.Grade);
        Assert.Equal(mood, rig.Save.Characters["hatsune_miku"].Mood);
        Assert.Equal(affection, rig.Save.Characters["hatsune_miku"].Affection);
    }

    [Fact]
    public void GameDay_Boundary_NeverDecreases_TA19_1()
    {
        using EngineRig rig = Rig();

        rig.Engine.Tick(Fx.T0 + (12 * Fx.Hour) - 1, 1);
        Assert.Equal(1, rig.Save.LastGameDay);
        rig.Engine.Tick(Fx.T0 + (12 * Fx.Hour), 2);
        Assert.Equal(2, rig.Save.LastGameDay);
        rig.Engine.Tick(Fx.T0 - (12 * Fx.Hour), 3);
        Assert.Equal(2, rig.Save.LastGameDay);
    }

    [Fact]
    public void Startup_ClampsFutureTimes_TA19_3()
    {
        SaveModel save = Fx.Save();
        save.LastBigGiftMs["hatsune_miku"] = Fx.T0 + (10 * Fx.Hour);
        save.CheerCooldowns["A#m1"] = Fx.T0 + Fx.Hour;
        save.Streaks["hatsune_miku"] = new Dictionary<string, StreakState> { ["talk"] = new(Fx.T0 + Fx.Hour, 3) };
        using var rig = new EngineRig(save);

        rig.Engine.Startup(Fx.T0);

        Assert.Equal(Fx.T0, save.LastBigGiftMs["hatsune_miku"]);
        Assert.Equal(Fx.T0, save.CheerCooldowns["A#m1"]);
        Assert.Equal(new StreakState(Fx.T0, 3), save.Streaks["hatsune_miku"]["talk"]);
    }

    [Fact]
    public void Startup_RunsCatchup_ReturnsReport_ClearsGate()
    {
        SaveModel save = Fx.Save();
        save.GateClosedAt = Fx.T0 - Fx.Hour;
        using var rig = new EngineRig(save);

        CatchupReport report = rig.Engine.Startup(Fx.T0);

        Assert.NotNull(report);
        Assert.Null(save.GateClosedAt);
        Assert.True(rig.Flusher.MarkDirtyCalls > 0);
    }

    [Fact]
    public void GateClosed_StopsSimulation_IngestStillApplied_ReopenClears()
    {
        using EngineRig rig = Rig();
        rig.Engine.GateClosed(Fx.T0 + Fx.Sec);
        Assert.Equal(Fx.T0 + Fx.Sec, rig.Save.GateClosedAt);

        rig.Engine.Tick(Fx.T0 + (2 * Fx.Sec), 2 * Fx.Sec);
        rig.Engine.Tick(Fx.T0 + (3 * Fx.Sec), 3 * Fx.Sec);
        Assert.Equal(0, rig.Save.SimClockMs);

        Open(rig, "A", Fx.T0 + (2 * Fx.Sec));
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", Fx.T0 + (3 * Fx.Sec), 10_000) }));
        Assert.Equal(1, rig.Save.Economy.Balance);

        CatchupReport report = rig.Engine.GateReopened(Fx.T0 + (4 * Fx.Sec));
        Assert.NotNull(report);
        Assert.Null(rig.Save.GateClosedAt);
        rig.Engine.Tick(Fx.T0 + (5 * Fx.Sec), 5 * Fx.Sec);
        Assert.Equal(2 * Fx.Sec, rig.Save.SimClockMs);
    }

    [Fact]
    public void Onboarding_NoSideEffectsUntilCalled_ThenJoinOnce()
    {
        var save = new SaveModel();
        using var rig = new EngineRig(save);

        Assert.Empty(save.Roster);
        Assert.False(save.Onboarded);
        Assert.False(File.Exists(rig.ChroniclePath));

        rig.Engine.CompleteOnboarding(Fx.T0);
        rig.Engine.CompleteOnboarding(Fx.T0 + 1);

        Assert.True(save.Onboarded);
        Assert.Equal(Fx.T0, save.FirstRunMs);
        Assert.Equal(new[] { "hatsune_miku" }, save.Roster.Select(m => m.CharId));
        Assert.Equal(50, save.Characters["hatsune_miku"].Mood);
        Assert.Equal(new[] { "desk_basic", "bed_basic" }, save.Furniture.Select(f => f.DefId));
        Assert.All(save.Furniture, f => Assert.True(f.IsDefault));
        Assert.Equal(new[] { "join" }, rig.ChronicleTypes());
        Assert.Equal(15, rig.Engine.Snapshot().Comfort);
    }

    [Fact]
    public void Ingest_MovesAppliedCursors_NullKeepsPrevious_MarksDirty()
    {
        using EngineRig rig = Rig();
        var cursor = new EventCursor("events-2023-11-14.jsonl", 120, null, null);
        var state = new TranscriptState(
            new Dictionary<string, FileCursor> { ["A"] = new(10, 10, 99) },
            new Dictionary<string, SeenIdEntry> { ["m1"] = new(500, Fx.T0) },
            Fx.T0 + 7);
        int before = rig.Flusher.MarkDirtyCalls;

        rig.Engine.Ingest(new IngestBatch(Fx.Batch().Scan, Array.Empty<HookEvent>(), cursor, state));
        rig.Engine.Ingest(Fx.Batch());

        Assert.Equal(cursor, rig.Save.Ingest.EventCursor);
        Assert.Equal(new FileCursor(10, 10, 99), rig.Save.Ingest.TranscriptCursors["A"]);
        Assert.Equal(new SeenIdEntry(500, Fx.T0), rig.Save.Ingest.SeenIds["m1"]);
        Assert.Equal(Fx.T0 + 7, rig.Save.Ingest.LastIngestMs);
        Assert.Equal(before + 2, rig.Flusher.MarkDirtyCalls);
    }

    [Fact]
    public void Command_UnknownAndNullTarget_AreRefused()
    {
        using EngineRig rig = Rig();

        Assert.Equal("command.unknown", rig.Engine.Command(new Command("photo", CharId: "hatsune_miku")).ReasonKey);
        Assert.Equal("tx.invalid_target", rig.Engine.Command(new Command("talk")).ReasonKey);
        Assert.Equal("tx.invalid_target", rig.Engine.Command(new Command("talk", CharId: "kagamine_rin")).ReasonKey);
        Assert.Null(rig.Engine.Snapshot().LastReaction);

        Assert.True(rig.Engine.Command(new Command("talk", CharId: "hatsune_miku")).Ok);
        Assert.Equal(ReactionKind.Normal, rig.Engine.Snapshot().LastReaction!.Kind);
    }

    [Fact]
    public void SnackCommand_PaysOnlyWhenAccepted()
    {
        using EngineRig rig = Rig(1_000);

        Assert.Equal(50, rig.Engine.Command(new Command("snack", CharId: "hatsune_miku")).Cost);
        Assert.Equal(50, rig.Engine.Command(new Command("snack", CharId: "hatsune_miku")).Cost);
        TxResult full = rig.Engine.Command(new Command("snack", CharId: "hatsune_miku"));

        Assert.True(full.Ok);
        Assert.Equal(0, full.Cost);
        Assert.Equal(ReactionKind.Full, rig.Engine.Snapshot().LastReaction!.Kind);
        Assert.Equal(900, rig.Save.Economy.Balance);

        using EngineRig poor = Rig(10);
        Assert.Equal("tx.insufficient_funds", poor.Engine.Command(new Command("snack", CharId: "hatsune_miku")).ReasonKey);
        Assert.Equal(50, poor.Save.Characters["hatsune_miku"].Mood);
    }

    [Fact]
    public void GiftItem_RefusedKeepsStockAndLimit_AcceptedConsumes_TA9_4()
    {
        using EngineRig rig = Rig(1_000);
        rig.Engine.Command(new Command("buy_item", TargetId: "baguette"));
        rig.Engine.Command(new Command("snack", CharId: "hatsune_miku"));
        rig.Engine.Command(new Command("snack", CharId: "hatsune_miku"));
        double affection = rig.Save.Characters["hatsune_miku"].Affection;

        Assert.True(rig.Engine.Command(new Command("gift", CharId: "hatsune_miku", TargetId: "baguette")).Ok);
        Assert.Equal(ReactionKind.Full, rig.Engine.Snapshot().LastReaction!.Kind);
        Assert.Equal(1, rig.Save.Items["baguette"]);
        Assert.Equal(affection, rig.Save.Characters["hatsune_miku"].Affection);
        Assert.False(rig.Save.LastBigGiftMs.ContainsKey("hatsune_miku"));

        rig.Engine.Tick(Fx.T0 + (10 * Fx.Min), 1);
        Assert.True(rig.Engine.Command(new Command("gift", CharId: "hatsune_miku", TargetId: "baguette")).Ok);
        Assert.Equal(0, rig.Save.Items["baguette"]);
        Assert.Equal(Fx.T0 + (10 * Fx.Min), rig.Save.LastBigGiftMs["hatsune_miku"]);
        Assert.Equal("gift.not_allowed", rig.Engine.Command(new Command("gift", CharId: "hatsune_miku", TargetId: "baguette")).ReasonKey);
    }

    [Fact]
    public void CheerCommand_OnlyWorkingUnit_ByInstanceId()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        string main = UnitIds.MainInstanceId("A", rig.Engine.State.Assignments["A"].AssignSeq);

        Assert.True(rig.Engine.Command(new Command("cheer", TargetId: main)).Ok);
        Assert.Equal(ReactionKind.Normal, rig.Engine.Snapshot().LastReaction!.Kind);
        Assert.True(rig.Save.CheerCooldowns.ContainsKey(main));
        Assert.True(rig.Engine.Command(new Command("cheer", TargetId: main)).Ok);
        Assert.Equal(ReactionKind.Invalid, rig.Engine.Snapshot().LastReaction!.Kind);

        Event(rig, "Stop", "A", Fx.T0 + (2 * Fx.Sec));
        Assert.Equal("cheer.not_working", rig.Engine.Command(new Command("cheer", TargetId: main)).ReasonKey);
        Assert.Equal("tx.invalid_target", rig.Engine.Command(new Command("cheer", TargetId: "nope#m1")).ReasonKey);
    }

    [Fact]
    public void RenameBuyFavorite_RecordChronicleWhereRequired()
    {
        using EngineRig rig = Rig(5_000);

        Assert.True(rig.Engine.Command(new Command("rename", CharId: "hatsune_miku", Text: "Hatsune")).Ok);
        Assert.Equal("rename.error.empty", rig.Engine.Command(new Command("rename", CharId: "hatsune_miku", Text: " ")).ReasonKey);
        Assert.True(rig.Engine.Command(new Command("buy_furniture", TargetId: "sofa")).Ok);
        Assert.True(rig.Engine.Command(new Command("favorite", CharId: "hatsune_miku")).Ok);

        Assert.Equal(new[] { "rename", "furniture_buy" }, rig.ChronicleTypes());
        Assert.Equal(new[] { "hatsune_miku" }, rig.Engine.Snapshot().FavoriteOrder);
        JsonElement rename = Fx.Lines(rig.ChroniclePath)[0];
        string expected = Fx.Str("chronicle.rename").Replace("{char}", Fx.Str("char.hatsune_miku.name"), StringComparison.Ordinal)
                                                    .Replace("{name}", "Hatsune", StringComparison.Ordinal);
        Assert.Equal(expected, rename.GetProperty("text").GetString());
    }

    [Fact]
    public void PlaceUnplaceCommands_ChangeComfort()
    {
        using EngineRig rig = Rig(5_000);
        rig.Engine.State.Economy.EnsureDefaultFurniture();
        rig.Engine.Command(new Command("buy_furniture", TargetId: "sofa"));
        string sofa = rig.Save.Furniture.Single(f => f.DefId == "sofa").Iid;

        Assert.Equal("place.slot_mismatch", rig.Engine.Command(new Command("place", TargetId: sofa, Slot: new SlotRef("wall", 0))).ReasonKey);
        Assert.True(rig.Engine.Command(new Command("place", TargetId: sofa, Slot: new SlotRef("floor", 1))).Ok);
        Assert.Equal(30, rig.Engine.Snapshot().Comfort);
        Assert.True(rig.Engine.Command(new Command("unplace", TargetId: sofa)).Ok);
        Assert.Equal(15, rig.Engine.Snapshot().Comfort);
    }

    [Fact]
    public void AffectionStageUp_IsChronicled()
    {
        using EngineRig rig = Rig();
        rig.Save.Characters["hatsune_miku"].Affection = 99;

        rig.Engine.Command(new Command("talk", CharId: "hatsune_miku"));

        JsonElement line = Fx.Lines(rig.ChroniclePath).Single();
        Assert.Equal("affection_stage_up", line.GetProperty("type").GetString());
        Assert.Equal(2, line.GetProperty("params").GetProperty("stage").GetInt32());
    }

    [Fact]
    public void Tick_WorkingSessionRaisesMood_SimClockAdvances()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0);

        rig.Engine.Tick(Fx.T0 + Fx.Sec, Fx.Sec);

        Assert.Equal(Fx.Sec, rig.Save.SimClockMs);
        Assert.True(rig.Save.Characters["hatsune_miku"].Mood > 50);
        Assert.True(rig.Save.Characters["hatsune_miku"].Affection > 0);
    }

    [Fact]
    public void Snapshot_ReflectsState()
    {
        using EngineRig rig = Rig(3_000, "hatsune_miku", "kagamine_rin");
        Open(rig, "A", Fx.T0 + Fx.Sec);
        rig.Engine.Command(new Command("start_upgrade"));

        BandModel model = rig.Engine.Snapshot();

        Assert.Equal(0, model.Balance);
        Assert.Equal(1, model.DormGrade);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, model.Roster.Select(r => r.CharId));
        Assert.Equal("A", model.Sessions.Single().Sid);
        Assert.Equal("hatsune_miku", model.Assignments.Single().CharId);
        Assert.Equal(2, model.UpgradeToGrade);
        Assert.Equal(Fx.T0 + (120 * Fx.Min), model.UpgradeDoneAtMs);
    }

    // PM decision 8: Tick fallback = Stop + G + 2 x transcripts poll period (3 s + 2 x 3 s = 9 s with default data).
    private static readonly long CloseFallback = Fx.G + (2 * Fx.Data.Timing.Poll.TranscriptsSec * Fx.Sec);

    private static (EngineRig Rig, long Stop) ClosingTurn(long tokens)
    {
        EngineRig rig = Rig();
        long t0 = Fx.T0 + Fx.Sec;
        Open(rig, "A", t0);
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", t0 + Fx.Sec, tokens) }));
        long stop = t0 + (5 * Fx.Sec);
        Event(rig, "Stop", "A", stop);
        return (rig, stop);
    }

    [Fact]
    public void ClosingTurn_NoBatchArrives_TickSettlesAtFallback()
    {
        (EngineRig rig, long stop) = ClosingTurn(3_000);
        using (rig)
        {
            Assert.Equal(0, Xp(rig, "hatsune_miku"));
            rig.Engine.Tick(stop + CloseFallback, 20 * Fx.Sec);
            Assert.Equal(Math.Log2(1 + 3_000), Xp(rig, "hatsune_miku"), 9);
        }
    }

    [Fact]
    public void ClosingTurn_TickJustBeforeFallback_DoesNotSettle()
    {
        (EngineRig rig, long stop) = ClosingTurn(3_000);
        using (rig)
        {
            rig.Engine.Tick(stop + CloseFallback - 1, 20 * Fx.Sec);
            Assert.Equal(0, Xp(rig, "hatsune_miku"));

            // A late delta (ts <= Stop) still joins the closing turn before the fallback settles it.
            rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", stop - 1, 1_000) }));
            rig.Engine.Tick(stop + CloseFallback, 21 * Fx.Sec);
            Assert.Equal(Math.Log2(1 + 4_000), Xp(rig, "hatsune_miku"), 9);
        }
    }

    [Fact]
    public void ClosingTurn_SettledByBatch_TickDoesNotSettleAgain()
    {
        (EngineRig rig, long stop) = ClosingTurn(3_000);
        using (rig)
        {
            rig.Engine.Ingest(Fx.Batch(pollStart: stop + Fx.G));
            double settled = Xp(rig, "hatsune_miku");
            Assert.Equal(Math.Log2(1 + 3_000), settled, 9);

            rig.Engine.Tick(stop + CloseFallback, 20 * Fx.Sec);
            rig.Engine.Tick(stop + (2 * CloseFallback), 21 * Fx.Sec);
            Assert.Equal(settled, Xp(rig, "hatsune_miku"));
        }
    }

    [Fact]
    public void Snapshot_FillsDisplayFields_OrphansExcluded()
    {
        SaveModel save = Fx.Save(5_000, "hatsune_miku", "kiritan");
        save.Characters["hatsune_miku"].Affection = 2_000;
        save.LastGameDay = 3;
        save.Furniture.Add(new SaveFurnitureItem { Iid = "f1", DefId = "sofa", Placed = new SlotRef("floor", 1) });
        save.Furniture.Add(new SaveFurnitureItem { Iid = "f2", DefId = "gone_table" });
        save.Items["negi"] = 2;
        using var rig = new EngineRig(save);
        rig.Engine.Tick(Fx.T0, 0);
        rig.Engine.Command(new Command("rename", CharId: "hatsune_miku", Text: "Hatsune"));
        rig.Engine.Command(new Command("talk", CharId: "hatsune_miku"));

        BandModel model = rig.Engine.Snapshot();

        CharacterView miku = Assert.Single(model.Characters!);
        Assert.Equal("Hatsune", miku.DisplayName);
        Assert.Equal(6, miku.Stage);
        Assert.True(miku.AffectionMax);
        Assert.Equal(MoodBand.Mid, miku.MoodBand);
        FurnitureView sofa = Assert.Single(model.Furniture!);
        Assert.Equal("f1", sofa.Iid);
        Assert.Equal(2, model.Items!["negi"]);
        Assert.Equal(new[] { rig.Engine.State.Chronicle.Subtitles.Current! }, model.Subtitles);
        Assert.Equal(ReactionKind.Normal, model.LastReaction!.Kind);
        Assert.Equal("hatsune_miku", model.LastReactionCharId);
        Assert.Equal(3, model.GameDay);
    }

    [Fact]
    public void Snapshot_Chat_AppearsWhenDue_ClearsAfterDisplaySeconds()
    {
        using EngineRig rig = Rig(0, "hatsune_miku", "kagamine_rin");
        Assert.Null(rig.Engine.Snapshot().Chat);

        long mono = 400 * Fx.Sec;
        rig.Engine.Tick(Fx.T0 + mono, mono);
        ChatLine chat = rig.Engine.Snapshot().Chat!;
        Assert.NotNull(chat);
        Assert.NotEqual("solo", chat.Kind);

        rig.Engine.Tick(Fx.T0 + mono + (4 * Fx.Sec) - 1, mono + (4 * Fx.Sec) - 1);
        Assert.Same(chat, rig.Engine.Snapshot().Chat);
        rig.Engine.Tick(Fx.T0 + mono + (4 * Fx.Sec), mono + (4 * Fx.Sec));
        Assert.Null(rig.Engine.Snapshot().Chat);
    }

    [Fact]
    public void ObserveScan_HeadlessFlag_EnablesTranscriptTurnEndFallback()
    {
        UnitState MainAfterTurnEnd(bool fallback)
        {
            GameData data = Fx.Data with { HookMapping = Fx.Data.HookMapping with { HeadlessTurnEndFallback = fallback } };
            using var rig = new EngineRig(Fx.Save(), data);
            rig.Engine.Tick(Fx.T0, 0);
            long ts = Fx.T0 + Fx.Sec;
            rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("SessionStart", "H", ts - 1) }));
            rig.Engine.Ingest(Fx.Batch(
                signals: new[] { Fx.Sig(SignalKind.Activity, "H", ts) },
                headless: new Dictionary<string, bool> { ["H"] = true }));
            rig.Engine.Ingest(Fx.Batch(signals: new[] { Fx.Sig(SignalKind.TurnEnd, "H", ts + Fx.Min) }));
            SessionView view = rig.Engine.Snapshot().Sessions.Single();
            Assert.True(view.Headless);
            return view.DisplayState ?? view.MainState;
        }

        Assert.Equal(UnitState.Humming, MainAfterTurnEnd(fallback: true));
        Assert.Equal(UnitState.Working, MainAfterTurnEnd(fallback: false));
    }

    [Fact]
    public void ObserveScan_CwdLearnedLater_FillsViewLinkKeyAndRegular()
    {
        using EngineRig rig = Rig();
        Event(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec);
        Assert.Null(rig.Engine.Snapshot().Sessions.Single().Cwd);
        Assert.Equal(string.Empty, rig.Save.SessionLinks["A"].CwdKey);

        rig.Engine.Ingest(Fx.Batch(cwdSeen: new Dictionary<string, string> { ["A"] = CwdA }));

        Assert.Equal(CwdA, rig.Engine.Snapshot().Sessions.Single().Cwd);
        Assert.Equal(FolderKeys.CwdKey(CwdA), rig.Save.SessionLinks["A"].CwdKey);
        Event(rig, "SessionEnd", "A", Fx.T0 + (2 * Fx.Sec));
        Assert.Equal("hatsune_miku", rig.Save.FolderRegulars[FolderKeys.CwdKey(CwdA)]);
    }

    private static EngineRig RestartWithLinks(out long now)
    {
        now = Fx.T0 + Fx.Hour;
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin");
        save.Ingest.EventCursor = new EventCursor("events-2023-11-14.jsonl", 500, null, null);
        save.SessionLinks["OPEN"] = new SessionLink("hatsune_miku", 1, Fx.T0, null, true, false, FolderKeys.CwdKey(CwdA));
        save.SessionLinks["GONE"] = new SessionLink("kagamine_rin", 1, Fx.T0, null, true, false, FolderKeys.CwdKey(CwdB));
        var rig = new EngineRig(save);
        rig.Events.Replay.Add(Fx.Ev("UserPromptSubmit", "OPEN", now - Fx.Min, cwd: CwdA));
        rig.Engine.Startup(now);
        rig.Engine.Tick(now, 0);
        return rig;
    }

    [Fact]
    public void Startup_SchedulesClosedLinkDeletion_DeletedAfterKeep_OpenLinkKept()
    {
        using EngineRig rig = RestartWithLinks(out long now);
        Assert.Equal("hatsune_miku", rig.Engine.State.Assignments["OPEN"].CharId);
        long keep = rig.Engine.State.LinkKeepMs;

        rig.Engine.Tick(now + keep, 1);

        Assert.False(rig.Save.SessionLinks.ContainsKey("GONE"));
        Assert.True(rig.Save.SessionLinks.ContainsKey("OPEN"));
    }

    [Fact]
    public void Startup_ClosedLinkKeptBeforeKeepElapses()
    {
        using EngineRig rig = RestartWithLinks(out long now);

        rig.Engine.Tick(now + rig.Engine.State.LinkKeepMs - 1, 1);

        Assert.True(rig.Save.SessionLinks.ContainsKey("GONE"));
        Assert.True(rig.Save.SessionLinks.ContainsKey("OPEN"));
    }

    [Fact]
    public void RecentlyClosed_KeptForOverlayMinutes_ThenDropped()
    {
        using EngineRig rig = Rig();
        Assert.Empty(rig.Engine.Snapshot().RecentlyClosed!);
        Open(rig, "A", Fx.T0 + Fx.Sec);
        long end = Fx.T0 + (2 * Fx.Sec);
        Event(rig, "SessionEnd", "A", end);

        ClosedSessionView closed = Assert.Single(rig.Engine.Snapshot().RecentlyClosed!);
        Assert.Equal(new ClosedSessionView("A", "hatsune_miku", CwdA, end), closed);

        long overlay = Fx.Data.Timing.OffDutyCardMin * Fx.Min;
        rig.Engine.Tick(end + overlay - 1, 1);
        Assert.Single(rig.Engine.Snapshot().RecentlyClosed!);
        rig.Engine.Tick(end + overlay, 2);
        Assert.Empty(rig.Engine.Snapshot().RecentlyClosed!);
    }

    [Fact]
    public void RecentlyClosed_SameSidReopened_IsRemoved()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        Event(rig, "SessionEnd", "A", Fx.T0 + (2 * Fx.Sec));
        Assert.Single(rig.Engine.Snapshot().RecentlyClosed!);

        Open(rig, "A", Fx.T0 + (3 * Fx.Sec));

        Assert.Empty(rig.Engine.Snapshot().RecentlyClosed!);
        Assert.Equal("A", rig.Engine.Snapshot().Sessions.Single().Sid);
    }

    [Fact]
    public void Preview_SameReasonAsCommand_NoSideEffects_NoRandomDraws()
    {
        using EngineRig rig = Rig(10);
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("X", Fx.T0, 10_000) }));
        var snack = new Command("snack", CharId: "hatsune_miku");
        int lines = Fx.Lines(rig.ChroniclePath).Count;

        TxResult preview = rig.Engine.Preview(snack);

        Assert.False(preview.Ok);
        Assert.Equal(10, rig.Save.Economy.Balance);
        Assert.Equal(1, rig.Engine.PendingDeltaCount);
        Assert.Equal(lines, Fx.Lines(rig.ChroniclePath).Count);
        Assert.Equal(50, rig.Save.Characters["hatsune_miku"].Mood);
        Assert.False(rig.Save.Streaks.ContainsKey("hatsune_miku"));
        Assert.Null(rig.Engine.Snapshot().LastReaction);
        Assert.Equal(preview, rig.Engine.Command(snack));

        // Gacha recruits: previewing many times must not move the random sequence.
        string[] five = { "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito" };
        string Recruited(bool withPreview)
        {
            SaveModel save = Fx.Save(100_000, five);
            save.Dorm.Grade = 5;
            using var r = new EngineRig(save, seed: 42);
            r.Engine.Tick(Fx.T0, 0);
            var recruit = new Command("recruit");
            if (withPreview)
            {
                for (int i = 0; i < 20; i++)
                {
                    Assert.Equal(new TxResult(true, null, 4_000), r.Engine.Preview(recruit));
                }

                Assert.Equal(5, save.Roster.Count);
                Assert.Equal(100_000, save.Economy.Balance);
            }

            Assert.True(r.Engine.Command(recruit).Ok);
            return save.Roster[^1].CharId;
        }

        Assert.Equal(Recruited(withPreview: false), Recruited(withPreview: true));
    }

    [Fact]
    public void Preview_Cheer_DoesNotStartCooldown()
    {
        using EngineRig rig = Rig();
        Open(rig, "A", Fx.T0 + Fx.Sec);
        var cheer = new Command("cheer", TargetId: UnitIds.MainInstanceId("A", rig.Engine.State.Assignments["A"].AssignSeq));

        Assert.True(rig.Engine.Preview(cheer).Ok);
        Assert.Empty(rig.Save.CheerCooldowns);
        Assert.True(rig.Engine.Command(cheer).Ok);
        Assert.Equal(ReactionKind.Normal, rig.Engine.Snapshot().LastReaction!.Kind);

        Event(rig, "Stop", "A", Fx.T0 + (2 * Fx.Sec));
        Assert.Equal("cheer.not_working", rig.Engine.Preview(cheer).ReasonKey);
        Assert.Equal(rig.Engine.Preview(cheer), rig.Engine.Command(cheer));
    }

    [Fact]
    public void Preview_MatchesCommand_ForStreakAndRefusals()
    {
        using EngineRig rig = Rig(100);
        var pet = new Command("pet", CharId: "hatsune_miku");
        for (int i = 0; i < 6; i++)
        {
            TxResult preview = rig.Engine.Preview(pet);
            Assert.Equal(preview, rig.Engine.Command(pet));
        }

        Assert.Equal(ReactionKind.SpecialRefuse, rig.Engine.Snapshot().LastReaction!.Kind);
        Command[] refused =
        {
            new("talk", CharId: "kagamine_rin"),
            new("photo", CharId: "hatsune_miku"),
            new("buy_furniture", TargetId: "sofa"),
            new("start_upgrade"),
            new("recruit"),
            new("rename", CharId: "hatsune_miku", Text: " "),
            new("gift", CharId: "hatsune_miku", TargetId: "baguette"),
            new("place", TargetId: "nope", Slot: new SlotRef("floor", 0)),
        };
        foreach (Command cmd in refused)
        {
            TxResult preview = rig.Engine.Preview(cmd);
            Assert.False(preview.Ok);
            Assert.Equal(preview, rig.Engine.Command(cmd));
        }
    }

    [Fact]
    public void Snapshot_RecruitCandidates_ExcludeRoster_ShrinkAfterRecruit()
    {
        using EngineRig rig = Rig();
        IReadOnlyList<string> before = rig.Engine.Snapshot().RecruitCandidates!;
        Assert.DoesNotContain("hatsune_miku", before);
        Assert.Contains("kagamine_rin", before);
        Assert.Equal(9, before.Count);

        Assert.True(rig.Engine.Command(new Command("recruit", TargetId: "kagamine_rin")).Ok);

        IReadOnlyList<string> after = rig.Engine.Snapshot().RecruitCandidates!;
        Assert.DoesNotContain("kagamine_rin", after);
        Assert.Equal(8, after.Count);
    }
}
