using System.Linq;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Plan 4 task 2 (F1, R39, R45): turn completion, Stop deferral while sub-agents live, completion-less turn closes.</summary>
public sealed class TurnEndTests
{
    private static HookEvent Stop(string sid, long ts, int? bg = null) =>
        new(ts, "Stop", sid, null, null, null, null, null, BgSubagents: bg);

    private static HookEvent Sub(string ev, string sid, long ts, string aid, string? type = "Explore") =>
        new(ts, ev, sid, aid, null, null, null, null, AgentType: type);

    private static AgentView.Core.Sessions.SessionTracker Working()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        return t;
    }

    [Fact]
    public void StopFromWorking_EmitsTurnEndAndTurnCompletedOnce_TA1_20()
    {
        var t = Working();
        var changes = t.Live(Stop("s", T0 + Sec));

        Assert.Equal(1, changes.Count(c => c.Kind == ChangeKind.TurnEnd));
        Assert.Equal(1, changes.Count(c => c.Kind == ChangeKind.TurnCompleted));
        Assert.Equal(UnitState.Humming, t.MainState("s"));
    }

    [Theory]
    [InlineData("PermissionRequest")]
    public void StopFromPermission_EmitsNoTurnCompleted_TA1_20(string ev)
    {
        var t = Working();
        t.Live(Ev(ev, "s", T0 + 1, tool: "Bash"));
        var changes = t.Live(Stop("s", T0 + Sec));

        Assert.Contains(changes, c => c.Kind == ChangeKind.TurnEnd);
        Assert.DoesNotContain(changes, c => c.Kind == ChangeKind.TurnCompleted);
    }

    [Fact]
    public void StopFromHumming_EmitsNoTurnCompleted_TA1_20()
    {
        var t = Working();
        t.Live(Stop("s", T0 + Sec));
        var changes = t.Live(Stop("s", T0 + 2 * Sec));

        Assert.DoesNotContain(changes, c => c.Kind == ChangeKind.TurnCompleted);
    }

    [Fact]
    public void CatchupAndStateReplay_NeverEmitTurnCompleted_TA1_20()
    {
        var t = Working();
        var changes = t.ApplyEvent(Stop("s", T0 + Sec), ApplyMode.Catchup);
        Assert.DoesNotContain(changes, c => c.Kind is ChangeKind.TurnCompleted or ChangeKind.TurnEnd);
    }

    [Fact]
    public void StopWithBackgroundSubagents_IsDeferred_TA1_25()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        var changes = t.Live(Stop("s", T0 + Sec, bg: 1));

        Assert.Empty(changes);
        Assert.Equal(UnitState.Working, t.MainState("s"));
        Assert.True(t.Session("s")!.SubagentWait);
    }

    [Fact]
    public void LastSubagentStop_AppliesTheDeferredStop_AtThatTime_TA1_25()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        t.Live(Stop("s", T0 + Sec, bg: 1));

        var changes = t.Live(Sub("SubagentStop", "s", T0 + 10 * Sec, "a1"));

        Assert.Equal(UnitState.Humming, t.MainState("s"));
        Assert.Equal(1, changes.Count(c => c.Kind == ChangeKind.TurnEnd));
        Assert.Equal(1, changes.Count(c => c.Kind == ChangeKind.TurnCompleted));
        Assert.Equal(T0 + 10 * Sec, changes.Single(c => c.Kind == ChangeKind.TurnEnd).Ts);
        Assert.False(t.Session("s")!.SubagentWait);
        // hum_base = the last SubagentStop: bored exactly Hum later.
        t.Tick(T0 + 10 * Sec + Hum);
        Assert.Equal(UnitState.Bored, t.MainState("s"));
    }

    [Fact]
    public void MainActivityAfterTheGraceWindow_DiscardsTheDeferredStop_TA1_25()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        t.Live(Stop("s", T0 + Sec, bg: 1));
        t.Live(Ev("PostToolUse", "s", T0 + Sec + G + 1));

        var changes = t.Live(Sub("SubagentStop", "s", T0 + 20 * Sec, "a1"));

        Assert.DoesNotContain(changes, c => c.Kind == ChangeKind.TurnEnd);
        Assert.Equal(UnitState.Working, t.MainState("s"));
    }

    [Fact]
    public void ActivityInsideTheGraceWindow_KeepsTheDeferredStop_TA1_25()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        t.Live(Stop("s", T0 + Sec, bg: 1));
        t.Live(Ev("PostToolUse", "s", T0 + Sec + G));

        var changes = t.Live(Sub("SubagentStop", "s", T0 + 20 * Sec, "a1"));

        Assert.Contains(changes, c => c.Kind == ChangeKind.TurnEnd);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void StopWithALiveUnitIsDeferredEvenWithoutBgCount_TA1_35(int? bg)
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        var stop = t.Live(Stop("s", T0 + Sec, bg));
        Assert.Empty(stop);
        Assert.True(t.Session("s")!.SubagentWait);

        var changes = t.Live(Sub("SubagentStop", "s", T0 + 9 * Sec, "a1"));
        Assert.Equal(UnitState.Humming, t.MainState("s"));
        Assert.Contains(changes, c => c.Kind == ChangeKind.TurnCompleted);
    }

    [Fact]
    public void StopWithNoUnitsAndNullBg_HumsAtOnce_TA1_35()
    {
        var t = Working();
        t.Live(Stop("s", T0 + Sec, null));
        Assert.Equal(UnitState.Humming, t.MainState("s"));
    }

    [Fact]
    public void SubagentWait_IsTrueWhileASubagentStartedAfterTheLastMainToolEvent()
    {
        var t = Working();
        Assert.False(t.Session("s")!.SubagentWait);

        t.Live(Sub("SubagentStart", "s", T0 + Sec, "a1"));
        Assert.True(t.Session("s")!.SubagentWait);

        t.Live(Ev("PostToolUse", "s", T0 + 2 * Sec));
        Assert.False(t.Session("s")!.SubagentWait);
    }

    [Fact]
    public void SubagentStop_LeavesACompletedRow_ClearedAtTurnEnd_R39()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        t.Live(Sub("SubagentStop", "s", T0 + 2, "a1"));
        Assert.Equal(new[] { "a1" }, t.Session("s")!.DoneSubagents!.Select(d => d.Aid).ToArray());
        DoneSubagentView row = Assert.Single(t.Session("s")!.DoneSubagents!);
        Assert.Equal(2, row.UnitNumber);
        Assert.Equal("Explore", row.AgentType);

        t.Live(Stop("s", T0 + 3));
        Assert.Empty(t.Session("s")!.DoneSubagents!);
    }

    [Fact]
    public void SubagentRestart_RevivesTheSameRowNumber_TA1_36()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        t.Live(Sub("SubagentStart", "s", T0 + 2, "a2"));
        int first = t.Sub("s", "a1")!.UnitNumber;
        t.Live(Sub("SubagentStop", "s", T0 + 3, "a1"));

        t.Live(Sub("SubagentStart", "s", T0 + 4, "a1"));

        Assert.Equal(first, t.Sub("s", "a1")!.UnitNumber);
        Assert.DoesNotContain("a1", t.Session("s")!.DoneSubagents!.Select(d => d.Aid));
    }

    [Fact]
    public void InterruptedTurn_EndsWithoutCompletion_TA1_32()
    {
        var t = Working();
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1"));
        t.Live(Sub("SubagentStop", "s", T0 + 2, "a1"));
        t.LiveSig(Sig(SignalKind.Interrupted, "s", T0 + 3 * Sec));

        var changes = t.Live(Ev("Notification", "s", T0 + 4 * Sec, kind: "idle_prompt"));

        Assert.Equal(UnitState.Humming, t.MainState("s"));
        Assert.Contains(changes, c => c.Kind == ChangeKind.TurnEnd);
        Assert.DoesNotContain(changes, c => c.Kind == ChangeKind.TurnCompleted);
        Assert.Empty(t.Session("s")!.DoneSubagents!);
    }

    [Fact]
    public void TranscriptTurnEnd_ThenIdlePrompt_StillCompletes_TA1_20()
    {
        var t = Working();
        t.LiveSig(Sig(SignalKind.TurnEnd, "s", T0 + 3 * Sec));

        var changes = t.Live(Ev("Notification", "s", T0 + 4 * Sec, kind: "idle_prompt"));

        Assert.Contains(changes, c => c.Kind == ChangeKind.TurnCompleted);
    }
}
