using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests.Tester;

/// <summary>
/// G1 tester, F1: boundary and error-path checks of the session state machine that the existing R1 tests do not pin down
/// (exact threshold milliseconds, every PrevState of a Closed change, sub-agent permission isolation, headless sessions,
/// default data files as the source of timing, mapping and state names).
/// </summary>
public sealed class F1_StateEdgeTests
{
    private const string S = "g1-s";

    // ---- data files are the source of values (SPEC F1: T > 1 h, mapping and names from data) ----

    [Fact]
    public void DefaultData_TimingMappingAndStateNames_AreReadFromDataFiles()
    {
        GameData data = GameDataLoader.Load(string.Empty).Data;

        // timing.json: off_duty_threshold_min is T and must exceed the 1 hour humming limit (SPEC F1 criterion "T longer than 1 hour").
        Assert.True(data.Timing.OffDutyThresholdMin > 60, "T must be longer than one hour.");
        Assert.Equal(60, data.Timing.HummingMin);

        // hook_mapping.json carries one rule per event row of the SPEC table, as data.
        var wanted = new Dictionary<string, string>
        {
            ["PermissionRequest"] = "permission_open",
            ["PostToolUse"] = "permission_close",
            ["PostToolUseFailure"] = "permission_close",
            ["Stop"] = "turn_end",
            ["SessionEnd"] = "session_end",
            ["SubagentStart"] = "unit_add",
            ["SubagentStop"] = "unit_remove",
        };
        foreach ((string ev, string action) in wanted)
        {
            Assert.Contains(data.HookMapping.Rules, r => r.Event == ev && r.Action == action);
        }

        Assert.Contains(data.HookMapping.Rules, r => r.Event == "Notification" && r.Kind == "idle_prompt" && r.Action == "idle_hint");

        // strings.ko.json: the six display names (SPEC F1 criterion, defaults are the Korean names).
        var names = new Dictionary<string, string>
        {
            ["state.working"] = "일하는 중",
            ["state.asking"] = "질문 있어요",
            ["state.permission"] = "허락해 주세요",
            ["state.humming"] = "콧노래 중",
            ["state.bored"] = "심심해요",
            ["state.off_duty"] = "퇴근",
        };
        foreach ((string key, string text) in names)
        {
            Assert.Equal(text, data.Strings.Strings[key]);
        }
    }

    [Fact]
    public void DefaultData_TrackerBoundaries_FollowTimingJson()
    {
        GameData data = GameDataLoader.Load(string.Empty).Data;
        var tracker = new SessionTracker(data.HookMapping, data.Timing);
        long hum = data.Timing.HummingMin * Min;
        long off = data.Timing.OffDutyThresholdMin * Min;
        tracker.Live(Ev("Stop", S, T0));

        Assert.Empty(tracker.Tick(T0 + hum - 1));
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        SessionChange bored = Assert.Single(tracker.Tick(T0 + hum));
        Assert.Equal(new SessionChange(ChangeKind.State, S, null, T0 + hum, UnitState.Bored), bored);

        Assert.Empty(tracker.Tick(T0 + off - 1));
        SessionChange closed = Assert.Single(tracker.Tick(T0 + off));
        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + off, UnitState.OffDuty, UnitState.Bored), closed);
    }

    // ---- threshold milliseconds ----

    [Fact]
    public void Humming_BecomesBoredExactlyAtOneHour_NotOneMillisecondBefore()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));

        Assert.Empty(tracker.Tick(T0 + Hum - 1));
        Assert.Equal(UnitState.Humming, tracker.MainState(S));

        IReadOnlyList<SessionChange> changes = tracker.Tick(T0 + Hum);
        Assert.Equal(new SessionChange(ChangeKind.State, S, null, T0 + Hum, UnitState.Bored), Assert.Single(changes));
    }

    [Fact]
    public void Bored_StaysUntilT_ThenClosesAtStopPlusT_CarryingBoredAsPrevState()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("Stop", S, T0));
        tracker.Tick(T0 + Hum);

        Assert.Empty(tracker.Tick(T0 + T - 1));
        Assert.Equal(UnitState.Bored, tracker.MainState(S));

        // The tick runs 20 minutes late; the close still carries base + T (K8), not the tick time.
        SessionChange closed = Assert.Single(tracker.Tick(T0 + T + 20 * Min));
        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + T, UnitState.OffDuty, UnitState.Bored), closed);
        Assert.Null(tracker.Session(S));
    }

    [Fact]
    public void AbandonedAsking_ClosesExactlyAtLastEventPlusT_PrevAsking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + Min, reference: "q1"));
        Assert.Equal(UnitState.Asking, tracker.MainState(S));

        Assert.Empty(tracker.Tick(T0 + Min + T - 1));
        SessionChange closed = Assert.Single(tracker.Tick(T0 + Min + T));
        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + Min + T, UnitState.OffDuty, UnitState.Asking), closed);
    }

    [Fact]
    public void AbandonedPermission_ClosesExactlyAtLastEventPlusT_PrevPermission()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        Assert.Empty(tracker.Tick(T0 + T - 1));
        SessionChange closed = Assert.Single(tracker.Tick(T0 + T));
        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + T, UnitState.OffDuty, UnitState.Permission), closed);
    }

    [Fact]
    public void StagnantWorking_ClosesExactlyAtLastActivityPlusT_PrevWorking()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));

        Assert.Empty(tracker.Tick(T0 + T - 1));
        SessionChange closed = Assert.Single(tracker.Tick(T0 + T));
        Assert.Equal(new SessionChange(ChangeKind.Closed, S, null, T0 + T, UnitState.OffDuty, UnitState.Working), closed);
    }

    // ---- baseline 1: Closed.State is OffDuty for every cause, PrevState is the state just before ----

    [Theory]
    [InlineData("working", UnitState.Working)]
    [InlineData("humming", UnitState.Humming)]
    [InlineData("bored", UnitState.Bored)]
    [InlineData("asking", UnitState.Asking)]
    [InlineData("permission", UnitState.Permission)]
    public void SessionEnd_FromEveryState_ClosesImmediately_StateOffDuty_PrevIsPreviousState(string label, UnitState expectedPrev)
    {
        SessionTracker tracker = Tracker();
        long endAt = T0 + 10 * Min;
        switch (label)
        {
            case "working":
                tracker.Live(Ev("PreToolUse", S, T0));
                break;
            case "humming":
                tracker.Live(Ev("Stop", S, T0));
                break;
            case "bored":
                tracker.Live(Ev("Stop", S, T0));
                tracker.Tick(T0 + Hum);
                endAt = T0 + Hum + Min;
                break;
            case "asking":
                tracker.Live(Ev("PreToolUse", S, T0));
                tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + Sec, reference: "q"));
                break;
            default:
                tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));
                break;
        }

        Assert.Equal(expectedPrev, tracker.MainState(S));
        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SessionEnd", S, endAt));

        SessionChange closed = Assert.Single(changes, c => c.Kind == ChangeKind.Closed);
        Assert.Equal(UnitState.OffDuty, closed.State);
        Assert.Equal(expectedPrev, closed.PrevState);
        Assert.Equal(endAt, closed.Ts);
        Assert.Null(tracker.Session(S));
        Assert.Equal(UnitState.OffDuty, tracker.MainState(S));
    }

    // ---- sub-agents ----

    [Fact]
    public void SubagentPermission_MarksOnlyThatUnit_MainKeepsWorking_AndOnlyItsOwnPostToolUseReleases()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SubagentStart", S, T0 + Sec, aid: "a1"));

        tracker.Live(Ev("PermissionRequest", S, T0 + 2 * Sec, aid: "a1", tool: "Bash"));
        Assert.Equal(UnitState.Permission, tracker.Sub(S, "a1")!.State);
        Assert.Equal(UnitState.Working, tracker.Displayed(S));

        // A main-agent PostToolUse of the same tool name must not release the sub-agent's request.
        tracker.Live(Ev("PostToolUse", S, T0 + 3 * Sec, tool: "Bash"));
        Assert.Equal(UnitState.Permission, tracker.Sub(S, "a1")!.State);

        // A different tool of the sub-agent does not release it either.
        tracker.Live(Ev("PostToolUse", S, T0 + 4 * Sec, aid: "a1", tool: "Read"));
        Assert.Equal(UnitState.Permission, tracker.Sub(S, "a1")!.State);

        tracker.Live(Ev("PostToolUse", S, T0 + 5 * Sec, aid: "a1", tool: "Bash"));
        Assert.Equal(UnitState.Working, tracker.Sub(S, "a1")!.State);
    }

    [Fact]
    public void SubagentPermission_ForUnknownAid_DoesNotCreateUnitOrChangeMain()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("PermissionRequest", S, T0 + Sec, aid: "ghost", tool: "Bash"));

        Assert.DoesNotContain(changes, c => c.Aid == "ghost");
        Assert.Null(tracker.Sub(S, "ghost"));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void DuplicateSubagentStart_DoesNotAddASecondUnit_StopOfUnknownAidIsIgnored()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SubagentStart", S, T0 + Sec, aid: "a1"));

        IReadOnlyList<SessionChange> again = tracker.Live(Ev("SubagentStart", S, T0 + 2 * Sec, aid: "a1"));
        IReadOnlyList<SessionChange> ghost = tracker.Live(Ev("SubagentStop", S, T0 + 3 * Sec, aid: "nope"));

        Assert.DoesNotContain(again, c => c.Kind == ChangeKind.UnitAdded);
        Assert.DoesNotContain(ghost, c => c.Kind == ChangeKind.UnitRemoved);
        Assert.Equal(new[] { 1, 2 }, tracker.Session(S)!.Units.Select(u => u.UnitNumber).ToArray());
    }

    [Fact]
    public void SubagentStart_OnClosedSession_OpensItAgain_WithSubUnit()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SessionEnd", S, T0 + Min));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SubagentStart", S, T0 + 2 * Min, aid: "a1"));

        Assert.Equal(new[] { ChangeKind.Opened, ChangeKind.UnitAdded }, changes.Kinds());
        Assert.Equal(2, tracker.Sub(S, "a1")!.UnitNumber);
    }

    [Fact]
    public void SessionEnd_WithWorkingSubagents_RemovesAllUnitsAtTheSameInstant()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SubagentStart", S, T0 + Sec, aid: "a1"));
        tracker.Live(Ev("SubagentStart", S, T0 + 2 * Sec, aid: "a2"));
        tracker.Live(Ev("Stop", S, T0 + 3 * Sec));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("SessionEnd", S, T0 + 4 * Sec));

        Assert.Equal(2, changes.Count(c => c.Kind == ChangeKind.UnitRemoved && c.Ts == T0 + 4 * Sec));
        Assert.Single(changes, c => c.Kind == ChangeKind.Closed);
        Assert.Null(tracker.Session(S));
    }

    // ---- Notification(idle_prompt) is only an auxiliary signal ----

    [Fact]
    public void IdlePrompt_FromSubagent_OrBeforeTheTurnEnd_OrOnHumming_ChangesNothing()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + 10 * Sec));

        // Sub-agent idle prompt (aid set) is ignored.
        Assert.Empty(tracker.Live(Ev("Notification", S, T0 + 20 * Sec, aid: "a1", kind: "idle_prompt")));
        Assert.Equal(UnitState.Working, tracker.MainState(S));

        // An idle prompt older than the transcript turn end does not pair with it.
        Assert.Empty(tracker.Live(Ev("Notification", S, T0 + 5 * Sec, kind: "idle_prompt")));
        Assert.Equal(UnitState.Working, tracker.MainState(S));

        // On a session that already hums, an idle prompt must not move the humming base: bored still comes at Stop + 1 h.
        SessionTracker second = Tracker();
        second.Live(Ev("Stop", S, T0));
        second.Live(Ev("Notification", S, T0 + 30 * Min, kind: "idle_prompt"));
        Assert.Empty(second.Tick(T0 + Hum - 1));
        Assert.Single(second.Tick(T0 + Hum), c => c.State == UnitState.Bored);
    }

    [Fact]
    public void IdlePrompt_ForUnknownOrClosedSession_DoesNotOpenASession()
    {
        SessionTracker tracker = Tracker();

        Assert.Empty(tracker.Live(Ev("Notification", "never-seen", T0, kind: "idle_prompt")));
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.Live(Ev("SessionEnd", S, T0 + Sec));
        Assert.Empty(tracker.Live(Ev("Notification", S, T0 + 2 * Sec, kind: "idle_prompt")));

        Assert.Empty(tracker.View());
    }

    // ---- headless / automation sessions (baseline 6: Headless = entrypoint != "cli", a guess until M3) ----

    [Fact]
    public void HeadlessSession_IsDetectedAndJudgedLikeAnyOther_NotExcluded()
    {
        SessionTracker tracker = Tracker();
        tracker.ObserveScan(new Dictionary<string, string> { ["auto"] = @"C:\ci" }, new Dictionary<string, bool> { ["auto"] = true });
        Assert.Empty(tracker.View());

        tracker.Live(Ev("SessionStart", "auto", T0 - 1));
        IReadOnlyList<SessionChange> opened = tracker.LiveSig(Sig(SignalKind.Activity, "auto", T0));
        Assert.Equal(new[] { ChangeKind.Opened }, opened.Kinds());
        SessionView view = tracker.Session("auto")!;
        Assert.True(view.Headless);
        Assert.Equal(UnitState.Working, view.MainState);
        Assert.Equal(@"C:\ci", view.Cwd);

        // Hook events of a headless session drive the same table.
        tracker.Live(Ev("PermissionRequest", "auto", T0 + Sec, tool: "Bash"));
        Assert.Equal(UnitState.Permission, tracker.MainState("auto"));
        tracker.Live(Ev("Stop", "auto", T0 + 2 * Sec));
        Assert.Equal(UnitState.Humming, tracker.MainState("auto"));

        // And the same thresholds close it (a single late tick passes through bored first, so the previous state is bored).
        SessionChange closed = Assert.Single(tracker.Tick(T0 + 2 * Sec + T), c => c.Kind == ChangeKind.Closed);
        Assert.Equal(UnitState.Bored, closed.PrevState);
    }

    [Fact]
    public void HeadlessFlag_CanFlipLater_LastObservationWins()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SessionStart", S, T0 - 1));
        tracker.LiveSig(Sig(SignalKind.Activity, S, T0));

        tracker.ObserveScan(new Dictionary<string, string>(), new Dictionary<string, bool> { [S] = true });
        Assert.True(tracker.Session(S)!.Headless);
        tracker.ObserveScan(new Dictionary<string, string>(), new Dictionary<string, bool> { [S] = false });
        Assert.False(tracker.Session(S)!.Headless);
    }

    // ---- selection and exclusion do not exist ----

    [Fact]
    public void AppSettings_HaveNoSessionSelectionOrExclusionItem()
    {
        string[] names = typeof(SaveSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name).ToArray();

        string[] forbidden = { "Exclude", "Include", "Ignore", "Select", "Filter", "Skip", "Whitelist", "Blacklist", "Allow", "Deny", "Session" };
        foreach (string name in names)
        {
            Assert.DoesNotContain(forbidden, f => name.Contains(f, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void TwoSessionsInDifferentFolders_AreJudgedIndependently_ThroughEveryState()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", "a", T0, cwd: @"C:\one"));
        tracker.Live(Ev("PermissionRequest", "b", T0 + Sec, tool: "Bash", cwd: @"C:\two"));
        tracker.Live(Ev("Stop", "c", T0 + 2 * Sec, cwd: @"C:\three"));

        Assert.Equal(UnitState.Working, tracker.MainState("a"));
        Assert.Equal(UnitState.Permission, tracker.MainState("b"));
        Assert.Equal(UnitState.Humming, tracker.MainState("c"));

        tracker.Live(Ev("SessionEnd", "a", T0 + 3 * Sec));
        tracker.Tick(T0 + 2 * Sec + Hum);

        Assert.Null(tracker.Session("a"));
        Assert.Equal(UnitState.Permission, tracker.MainState("b"));
        Assert.Equal(UnitState.Bored, tracker.MainState("c"));
        Assert.Equal(new[] { "b", "c" }, tracker.View().Select(v => v.Sid).ToArray());
    }
}
