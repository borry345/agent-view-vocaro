using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>R1 transition table (one or more tests per row), R19 grace, K8 close times, n-units and ApplyMode filtering.</summary>
public sealed class SessionTrackerTests
{
    private const string S = "s1";

    // ---- R1 row 1: (none)/off_duty + activity -> working, opened ----

    [Fact]
    public void R1_01_NewSession_AnyHookEvent_OpensWorking()
    {
        SessionTracker tracker = Tracker();
        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PreToolUse", S, T0, cwd: @"C:\work\a"));

        SessionChange opened = Assert.Single(changes);
        Assert.Equal(new SessionChange(ChangeKind.Opened, S, null, T0, UnitState.Working), opened);
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_01_TranscriptActivityAfterSessionStart_OpensWorking_TA1_34()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SessionStart", S, T0 - 1));
        IReadOnlyList<SessionChange> changes = tracker.LiveSig(Sig(SignalKind.Activity, S, T0));

        Assert.Equal(new[] { ChangeKind.Opened }, changes.Kinds());
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_01_OffDutyBySessionEnd_NewActivity_Reopens()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SessionEnd", S, T0 + Min));
        Assert.Null(tracker.Session(S));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PreToolUse", S, T0 + 2 * Min));

        Assert.Equal(new[] { ChangeKind.Opened }, changes.Kinds());
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_01_DueThreshold_ApplyEventEmitsClosedBeforeOpened_O()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));

        // No Tick ran; the event arrives 5 h later. The previous round closes at T0 + T first, then the session reopens.
        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PreToolUse", S, T0 + 5 * Hour));

        Assert.Equal(new[] { ChangeKind.State, ChangeKind.Closed, ChangeKind.Opened }, changes.Kinds());
        Assert.Equal(T0 + Hum, changes[0].Ts);
        Assert.Equal(UnitState.Bored, changes[0].State);
        Assert.Equal(T0 + T, changes[1].Ts);
        Assert.Equal(T0 + 5 * Hour, changes[2].Ts);
    }

    // ---- R1 row 2: any(except off_duty) + PermissionRequest(no aid) -> permission ----

    [Fact]
    public void R1_02_PermissionRequest_SetsPermission_AndFirstWaitCandidate()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PermissionRequest", S, T0 + Sec, tool: "Bash"));

        Assert.Equal(new[] { ChangeKind.State, ChangeKind.FirstWait }, changes.Kinds());
        Assert.Equal(UnitState.Permission, changes[0].State);
        Assert.Equal(UnitState.Permission, tracker.MainState(S));
    }

    [Fact]
    public void R1_02_PermissionRequest_OnNewSession_OpensThenPermission()
    {
        SessionTracker tracker = Tracker();

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        Assert.Equal(new[] { ChangeKind.Opened, ChangeKind.State, ChangeKind.FirstWait }, changes.Kinds());
        Assert.Equal(UnitState.Permission, tracker.MainState(S));
    }

    // ---- R1 row 3: permission + PostToolUse/Failure(same tool) -> asking or working when the multiset empties ----

    [Fact]
    public void R1_03_TwoBashRequests_OnePostToolUseKeeps_TwoRelease_TA1_2()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));
        tracker.Live(Ev("PermissionRequest", S, T0 + 1, tool: "Bash"));

        tracker.Live(Ev("PostToolUse", S, T0 + 2, tool: "Bash"));
        Assert.Equal(UnitState.Permission, tracker.MainState(S));

        tracker.Live(Ev("PostToolUse", S, T0 + 3, tool: "Bash"));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_03_OtherToolPostToolUse_DoesNotRelease()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        tracker.Live(Ev("PostToolUse", S, T0 + 1, tool: "Read"));

        Assert.Equal(UnitState.Permission, tracker.MainState(S));
    }

    [Fact]
    public void R1_03_PostToolUseFailure_Releases()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Edit"));

        tracker.Live(Ev("PostToolUseFailure", S, T0 + 1, tool: "Edit"));

        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_03_ReleaseWhileAskOpen_GoesToAsking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));
        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 1, reference: "tu1"));

        tracker.Live(Ev("PostToolUse", S, T0 + 2, tool: "Bash"));

        Assert.Equal(UnitState.Asking, tracker.MainState(S));
    }

    // ---- R1 row 4: any + ask_open -> permission stays, otherwise asking ----

    [Fact]
    public void R1_04_AskOpen_FromWorking_GoesAsking_WithFirstWait()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));

        IReadOnlyList<SessionChange> changes = tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 1, reference: "tu1"));

        Assert.Equal(new[] { ChangeKind.State, ChangeKind.FirstWait }, changes.Kinds());
        Assert.Equal(UnitState.Asking, tracker.MainState(S));
    }

    [Fact]
    public void R1_04_AskOpen_WhilePermission_KeepsPermission()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 1, reference: "tu1"));

        Assert.Equal(UnitState.Permission, tracker.MainState(S));
    }

    // ---- AskUserQuestion also fires PermissionRequest: it is a question, not an approval (tech 04-F01 "?" two sources) ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void R1_04_AskUserQuestionPermissionRequest_IsAsking(bool transcriptFirst)
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        if (transcriptFirst)
        {
            tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 1, reference: "tu1"));
        }

        tracker.Live(Ev("PermissionRequest", S, T0 + 2, tool: "AskUserQuestion"));
        if (!transcriptFirst)
        {
            Assert.Equal(UnitState.Asking, tracker.MainState(S));
            tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 3, reference: "tu1"));
        }

        Assert.Equal(UnitState.Asking, tracker.MainState(S));

        tracker.LiveSig(Sig(SignalKind.AskClose, S, T0 + 4, reference: "tu1"));

        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_05_AskUserQuestionPostToolUse_ReturnsToWorking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "AskUserQuestion"));

        tracker.Live(Ev("PostToolUse", S, T0 + 1, tool: "AskUserQuestion"));

        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    // ---- R1 row 5: asking + ask_close -> working when the multiset is empty ----

    [Fact]
    public void R1_05_AskClose_ReturnsToWorking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 1, reference: "tu1"));

        tracker.LiveSig(Sig(SignalKind.AskClose, S, T0 + 2, reference: "tu1"));

        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    // ---- R1 row 6: permission + transcript denied -> multiset cleared -> working ----

    [Fact]
    public void R1_06_Denied_ClearsMultiset_ReturnsWorking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));
        tracker.Live(Ev("PermissionRequest", S, T0 + 1, tool: "Bash"));

        tracker.LiveSig(Sig(SignalKind.Denied, S, T0 + 2));

        Assert.Equal(UnitState.Working, tracker.MainState(S));
        // The multiset is empty: a later request needs only one release.
        tracker.Live(Ev("PermissionRequest", S, T0 + 3, tool: "Bash"));
        tracker.Live(Ev("PostToolUse", S, T0 + 4, tool: "Bash"));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    // ---- R1 row 7: any(except off_duty) + Stop(no aid) -> humming ----

    [Fact]
    public void R1_07_Stop_FromPermission_ClearsAndHums_WithTurnEnd()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("Stop", S, T0 + Sec));

        Assert.Equal(new[] { ChangeKind.TurnEnd, ChangeKind.State }, changes.Kinds());
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        // Multiset was cleared: waking up later is plain working, not permission.
        tracker.Live(Ev("PostToolUse", S, T0 + Min, tool: "Bash"));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_07_Stop_FromAsking_ClearsAsking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 1, reference: "tu1"));

        tracker.Live(Ev("Stop", S, T0 + 2));

        Assert.Equal(UnitState.Humming, tracker.MainState(S));
    }

    // ---- R1 row 8: working + transcript turn_end/interrupted AND later Notification(idle_prompt) -> humming ----

    [Fact]
    public void R1_08_TranscriptTurnEnd_ThenIdlePrompt_Hums_HumBaseIsSignalTs_C5()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("Notification", S, T0 + 2 * Min, kind: "idle_prompt"));

        // F1 5단계 (TA1-20): the idle_prompt auxiliary path from working is a normal completion.
        Assert.Equal(new[] { ChangeKind.TurnEnd, ChangeKind.State, ChangeKind.TurnCompleted }, changes.Kinds());
        Assert.Equal(T0 + Min, changes[0].Ts);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        // hum_base = transcript signal ts: bored exactly one hour after it.
        tracker.Tick(T0 + Min + Hum - 1);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        tracker.Tick(T0 + Min + Hum);
        Assert.Equal(UnitState.Bored, tracker.MainState(S));
    }

    [Fact]
    public void R1_08_Interrupted_ThenIdlePrompt_Hums()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.Interrupted, S, T0 + Min));

        tracker.Live(Ev("Notification", S, T0 + 2 * Min, kind: "idle_prompt"));

        Assert.Equal(UnitState.Humming, tracker.MainState(S));
    }

    [Fact]
    public void R1_08_TranscriptTurnEndAlone_StaysWorking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));

        IReadOnlyList<SessionChange> changes = tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min));

        Assert.Empty(changes);
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_08_IdlePromptAlone_ChangesNothing_TA1_7()
    {
        SessionTracker tracker = Tracker();
        Assert.Empty(tracker.Live(Ev("Notification", S, T0, kind: "idle_prompt")));
        Assert.Null(tracker.Session(S));

        tracker.Live(Ev("PreToolUse", S, T0 + 1));
        Assert.Empty(tracker.Live(Ev("Notification", S, T0 + 2, kind: "idle_prompt")));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void R1_08_ActivityBetweenTurnEndAndIdle_CancelsAuxiliaryPath()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min));
        tracker.Live(Ev("PreToolUse", S, T0 + 2 * Min));

        tracker.Live(Ev("Notification", S, T0 + 3 * Min, kind: "idle_prompt"));

        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    // ---- R1 row 9: humming + 60 min -> bored; TA1-5 ----

    [Fact]
    public void R1_09_10_StopTimeline_HummingBoredOffDuty_TA1_5()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));

        tracker.Tick(T0 + Hum - 1);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));

        IReadOnlyList<SessionChange> bored = tracker.Tick(T0 + Hum);
        Assert.Equal(new SessionChange(ChangeKind.State, S, null, T0 + Hum, UnitState.Bored), Assert.Single(bored));

        tracker.Tick(T0 + T - 1);
        Assert.Equal(UnitState.Bored, tracker.MainState(S));

        IReadOnlyList<SessionChange> closed = tracker.Tick(T0 + T);
        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + T, UnitState.OffDuty, UnitState.Bored), Assert.Single(closed));
        Assert.Null(tracker.Session(S));
    }

    [Fact]
    public void R1_09_HummingBase_UsesLatestSubEvent_TA1_5()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0 - Min, aid: "a1"));
        tracker.Live(Ev("Stop", S, T0));
        long t1 = T0 + 10 * Min;
        tracker.Live(Ev("SubagentStop", S, t1, aid: "a1"));

        tracker.Tick(T0 + Hum);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        tracker.Tick(t1 + Hum - 1);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        tracker.Tick(t1 + Hum);
        Assert.Equal(UnitState.Bored, tracker.MainState(S));
        IReadOnlyList<SessionChange> closed = tracker.Tick(t1 + T + Hour);
        Assert.Equal(t1 + T, Assert.Single(closed).Ts);
    }

    // ---- R1 row 10: humming/bored >= T -> off_duty, Ts = base + T (K8) ----

    [Fact]
    public void R1_10_ThresholdClose_TsIsBasePlusT_NotNow_K8()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));

        // A single tick three hours late still closes at exactly base + T.
        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + 6 * Hour);

        SessionChange closed = changes.Single(c => c.Kind == ChangeKind.Closed);
        Assert.Equal(T0 + T, closed.Ts);
        Assert.Equal(UnitState.Bored, closed.PrevState);
        Assert.Equal(new[] { ChangeKind.State, ChangeKind.Closed }, changes.Kinds());
    }

    // ---- R1 row 11: asking/permission + now - last event >= T -> off_duty at last event + T ----

    [Fact]
    public void R1_11_AbandonedPermission_ClosesAtLastEventPlusT_PrevPermission()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));
        tracker.Live(Ev("PostToolUse", S, T0 + Min, tool: "Read"));

        Assert.Empty(tracker.Tick(T0 + Min + T - 1));
        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + 10 * Hour);

        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + Min + T, UnitState.OffDuty, UnitState.Permission), Assert.Single(changes));
    }

    [Fact]
    public void R1_11_AbandonedAsking_ClosesAtLastEventPlusT()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + Sec, reference: "tu1"));

        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + Sec + T);

        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + Sec + T, UnitState.OffDuty, UnitState.Asking), Assert.Single(changes));
    }

    // ---- R1 row 12: working + no activity for T and no working sub -> off_duty (C1) ----

    [Fact]
    public void R1_12_StagnantWorking_ClosesAtLastActivityPlusT_C1()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));

        Assert.Empty(tracker.Tick(T0 + T - 1));
        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + 4 * Hour);

        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + T, UnitState.OffDuty, UnitState.Working), Assert.Single(changes));
    }

    [Fact]
    public void R1_12_StagnantWorking_WithRecentWorkingSub_DoesNotClose()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SubagentStart", S, T0 + 2 * Hour, aid: "a1"));

        Assert.Empty(tracker.Tick(T0 + T + Min));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    // ---- R1 row 13: humming/bored + activity ts > hum_base + G -> working (R19, K9) ----

    [Fact]
    public void R1_13_LatePostToolUseWithinGrace_KeepsHumming_TA1_12()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0 - Min));
        tracker.Live(Ev("Stop", S, T0));

        // Read after Stop but stamped inside the grace window (async reorder).
        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PostToolUse", S, T0 + G, tool: "Bash"));

        Assert.Empty(changes);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        Assert.Equal(T0 + G, tracker.Session(S)!.LastEventTs);
    }

    [Fact]
    public void R1_13_ActivityAfterGrace_Wakes_TA1_12()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PostToolUse", S, T0 + G + 1, tool: "Bash"));

        Assert.Equal(new SessionChange(ChangeKind.State, S, null, T0 + G + 1, UnitState.Working), Assert.Single(changes));
    }

    [Fact]
    public void R1_13_TranscriptActivityWithinGrace_KeepsHumming_AfterGraceWakesBored()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));
        tracker.LiveSig(Sig(SignalKind.Activity, S, T0 + 1));
        Assert.Equal(UnitState.Humming, tracker.MainState(S));

        tracker.Tick(T0 + Hum);
        Assert.Equal(UnitState.Bored, tracker.MainState(S));
        tracker.LiveSig(Sig(SignalKind.Activity, S, T0 + Hum + Min));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    // ---- R1 row 14: any + SessionEnd -> off_duty, units removed, closed with the previous state (L5) ----

    [Fact]
    public void R1_14_SessionEnd_RemovesUnits_ClosedCarriesPrevious_TA1_4()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));
        tracker.Live(Ev("SubagentStart", S, T0 + 1, aid: "a1"));
        tracker.Live(Ev("SubagentStart", S, T0 + 2, aid: "a2"));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SessionEnd", S, T0 + 3));

        Assert.Equal(new[] { ChangeKind.UnitRemoved, ChangeKind.UnitRemoved, ChangeKind.Closed }, changes.Kinds());
        Assert.Equal(UnitState.Humming, changes[2].PrevState);
        tracker.Tick(T0 + 4);
        Assert.Null(tracker.Session(S));
        Assert.Empty(tracker.View());
    }

    [Fact]
    public void R1_14_SessionEnd_FromPermission_PreviousIsPermission()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SessionEnd", S, T0 + 1));

        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + 1, UnitState.OffDuty, UnitState.Permission), Assert.Single(changes));
    }

    [Fact]
    public void R1_14_SessionEnd_ForUnknownOrClosedSession_DoesNothing()
    {
        SessionTracker tracker = Tracker();
        Assert.Empty(tracker.Live(Ev("SessionEnd", S, T0)));
        tracker.Live(Ev("PreToolUse", S, T0 + 1));
        tracker.Live(Ev("SessionEnd", S, T0 + 2));

        Assert.Empty(tracker.Live(Ev("SessionEnd", S, T0 + 3)));
        Assert.Null(tracker.Session(S));
    }

    // ---- n-unit rows ----

    [Fact]
    public void Unit_SubagentStart_AddsWorkingUnit_SmallestFreeNumber()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0, aid: "a1"));
        tracker.Live(Ev("SubagentStart", S, T0 + 1, aid: "a2"));
        tracker.Live(Ev("SubagentStop", S, T0 + 2, aid: "a1"));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SubagentStart", S, T0 + 3, aid: "a3"));

        Assert.Equal(new SessionChange(ChangeKind.UnitAdded, S, "a3", T0 + 3, UnitState.Working), Assert.Single(changes));
        Assert.Equal(2, tracker.Sub(S, "a3")!.UnitNumber);
        Assert.Equal(3, tracker.Sub(S, "a2")!.UnitNumber);
        Assert.Equal(1, tracker.Session(S)!.Units.Single(u => u.Aid == null).UnitNumber);
    }

    [Fact]
    public void Unit_SubagentStop_RemovesUnit()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0, aid: "a1"));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SubagentStop", S, T0 + 1, aid: "a1"));

        Assert.Equal(new SessionChange(ChangeKind.UnitRemoved, S, "a1", T0 + 1), Assert.Single(changes));
        Assert.Null(tracker.Sub(S, "a1"));
    }

    [Fact]
    public void Unit_PermissionWithAid_OnlyMarksThatUnit_TA1_3()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SubagentStart", S, T0 + 1, aid: "a1"));

        tracker.Live(Ev("PermissionRequest", S, T0 + 2, aid: "a1", tool: "Bash"));

        Assert.Equal(UnitState.Permission, tracker.Sub(S, "a1")!.State);
        Assert.Equal(UnitState.Working, tracker.MainState(S));

        tracker.Live(Ev("PostToolUse", S, T0 + 3, aid: "a1", tool: "Bash"));
        Assert.Equal(UnitState.Working, tracker.Sub(S, "a1")!.State);
    }

    [Fact]
    public void Unit_DeniedWithAid_ClearsThatUnit()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0, aid: "a1"));
        tracker.Live(Ev("PermissionRequest", S, T0 + 1, aid: "a1", tool: "Bash"));

        tracker.LiveSig(Sig(SignalKind.Denied, S, T0 + 2, aid: "a1"));

        Assert.Equal(UnitState.Working, tracker.Sub(S, "a1")!.State);
    }

    [Fact]
    public void Unit_NoEventForT_IsRemoved_AtLastTsPlusT()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0, aid: "a1"));
        tracker.Live(Ev("PreToolUse", S, T0 + 2 * Hour));

        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + T);

        Assert.Equal(new SessionChange(ChangeKind.UnitRemoved, S, "a1", T0 + T), Assert.Single(changes));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void Unit_MainStopWithWorkingSub_DisplaysWorking_DoesNotClose_TA1_6()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0, aid: "a1"));
        tracker.Live(Ev("Stop", S, T0 + Min));

        // F1 5단계 (TA1-35): the Stop is held while a sub-agent lives, so the main stays working instead of humming.
        Assert.Equal(UnitState.Working, tracker.MainState(S));
        Assert.Equal(UnitState.Working, tracker.Displayed(S));

        // Sub-agent keeps reporting tool events: the session never reaches its threshold.
        for (long t = T0 + 30 * Min; t <= T0 + 5 * Hour; t += 30 * Min)
        {
            tracker.Live(Ev("PostToolUse", S, t, aid: "a1", tool: "Read"));
            Assert.DoesNotContain(tracker.Tick(t), c => c.Kind == ChangeKind.Closed);
        }

        Assert.Equal(UnitState.Working, tracker.Displayed(S));
        tracker.Live(Ev("SubagentStop", S, T0 + 5 * Hour + 1, aid: "a1"));
        Assert.Equal(UnitState.Humming, tracker.Displayed(S));
    }

    // ---- data, identity and modes ----

    [Fact]
    public void IgnoredSessionId_FromData_NeverOpens()
    {
        SessionTracker tracker = Tracker();

        Assert.Empty(tracker.Live(Ev("PreToolUse", "selftest", T0)));
        Assert.Empty(tracker.LiveSig(Sig(SignalKind.Activity, "selftest", T0)));
        Assert.Empty(tracker.View());
    }

    [Fact]
    public void Mapping_IsReadFromData_TA1_9()
    {
        var mapping = new HookMappingConfig(1, new[] { new HookRule("Halt", null, "turn_end") }, false, Array.Empty<string>());
        var tracker = new SessionTracker(mapping, Timing());
        tracker.Live(Ev("PreToolUse", S, T0));

        tracker.Live(Ev("Stop", S, T0 + Min));
        Assert.Equal(UnitState.Working, tracker.MainState(S));

        tracker.Live(Ev("Halt", S, T0 + 2 * Min));
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
    }

    [Fact]
    public void Cwd_FirstObservationIsFixed_TA1_16()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0, cwd: @"C:\work\first"));

        tracker.Live(Ev("PostToolUse", S, T0 + 1, cwd: @"C:\work\second"));

        Assert.Equal(@"C:\work\first", tracker.Session(S)!.Cwd);
    }

    [Fact]
    public void LateOlderEvent_DoesNotMoveLastEventTimeBackwards()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0 + Min));

        tracker.Live(Ev("PreToolUse", S, T0));

        Assert.Equal(T0 + Min, tracker.Session(S)!.LastEventTs);
    }

    [Fact]
    public void SeparateSessions_AreIndependent()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", "a", T0));
        tracker.Live(Ev("PermissionRequest", "b", T0, tool: "Bash"));

        Assert.Equal(UnitState.Humming, tracker.MainState("a"));
        Assert.Equal(UnitState.Permission, tracker.MainState("b"));
        Assert.Equal(new[] { "a", "b" }, tracker.View().Select(v => v.Sid));
    }

    [Fact]
    public void StateMode_ChangesStateButReturnsNothing_TA1_8()
    {
        SessionTracker tracker = Tracker();

        Assert.Empty(tracker.ApplyEvent(Ev("PreToolUse", S, T0), ApplyMode.State));
        Assert.Empty(tracker.ApplyEvent(Ev("Stop", S, T0 + 1), ApplyMode.State));
        tracker.ApplyEvent(Ev("SessionStart", "s2", T0 - 1), ApplyMode.State);
        Assert.Empty(tracker.ApplySignals(new[] { Sig(SignalKind.Activity, "s2", T0) }, ApplyMode.State));

        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        Assert.Equal(UnitState.Working, tracker.MainState("s2"));
    }

    [Fact]
    public void CatchupMode_ReturnsOnlyOpenedAndClosed_TA1_8()
    {
        SessionTracker tracker = Tracker();

        IReadOnlyList<SessionChange> opened = tracker.ApplyEvent(Ev("PermissionRequest", S, T0, tool: "Bash"), ApplyMode.Catchup);
        IReadOnlyList<SessionChange> stop = tracker.ApplyEvent(Ev("Stop", S, T0 + 1), ApplyMode.Catchup);
        IReadOnlyList<SessionChange> sub = tracker.ApplyEvent(Ev("SubagentStart", S, T0 + 2, aid: "a1"), ApplyMode.Catchup);
        IReadOnlyList<SessionChange> end = tracker.ApplyEvent(Ev("SessionEnd", S, T0 + 3), ApplyMode.Catchup);

        Assert.Equal(new[] { ChangeKind.Opened }, opened.Kinds());
        Assert.Empty(stop);
        Assert.Empty(sub);
        Assert.Equal(new[] { ChangeKind.Closed }, end.Kinds());
    }

    [Fact]
    public void CatchupReplay_TickBeforeEachEventTs_ReproducesCloseThenReopen_TA18_2()
    {
        SessionTracker tracker = Tracker();
        tracker.ApplyEvent(Ev("Stop", S, T0), ApplyMode.State);

        // Catch-up replays one event at T0 + 5h; the runner ticks to ev.Ts first (K8).
        HookEvent ev = Ev("PreToolUse", S, T0 + 5 * Hour);
        IReadOnlyList<SessionChange> tick = tracker.Tick(ev.Ts);
        IReadOnlyList<SessionChange> apply = tracker.ApplyEvent(ev, ApplyMode.Catchup);

        Assert.Equal(T0 + T, tick.Single(c => c.Kind == ChangeKind.Closed).Ts);
        Assert.Equal(new SessionChange(ChangeKind.Opened, S, null, T0 + 5 * Hour, UnitState.Working), Assert.Single(apply));
    }

    [Fact]
    public void CatchupReplay_TranscriptOnlySession_StagnantCloseIsActivityPlusT_TA18_6()
    {
        SessionTracker tracker = Tracker();
        long a = T0 + 20 * Min;
        tracker.ApplyEvent(Ev("SessionStart", S, T0 - 1), ApplyMode.Catchup);
        tracker.ApplySignals(new[] { Sig(SignalKind.Activity, S, T0), Sig(SignalKind.Activity, S, a) }, ApplyMode.Catchup);

        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + 9 * Hour);

        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, a + T, UnitState.OffDuty, UnitState.Working), Assert.Single(changes));
    }

    [Fact]
    public void NoSessions_NoUnitWorking()
    {
        SessionTracker tracker = Tracker();

        Assert.Empty(tracker.Tick(T0));
        Assert.Empty(tracker.View());
    }
}
