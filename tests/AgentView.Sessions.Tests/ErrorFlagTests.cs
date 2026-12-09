using System.Linq;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Plan 4 task 3 (F1, R44, TA1-27): the error flag, its three sources and its release.</summary>
public sealed class ErrorFlagTests
{
    private static SessionTracker Real()
    {
        GameData data = AgentView.Data.GameDataLoader.Load(string.Empty).Data;
        return new SessionTracker(data.HookMapping, data.Timing);
    }

    private static HookEvent Sub(string ev, string sid, long ts, string aid, string? type) =>
        new(ts, ev, sid, aid, null, null, null, null, AgentType: type);

    [Fact]
    public void StopFailure_EndsTheTurnWithoutCompletionAndRaisesError_TA1_27()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("PostToolUse", "other", T0));

        var changes = t.Live(Ev("StopFailure", "s", T0 + Sec));

        Assert.Equal(UnitState.Humming, t.MainState("s"));
        Assert.Contains(changes, c => c.Kind == ChangeKind.TurnEnd);
        Assert.DoesNotContain(changes, c => c.Kind == ChangeKind.TurnCompleted);
        Assert.True(t.Session("s")!.Error);
        Assert.False(t.Session("other")!.Error);
        Assert.True(t.Session("s")!.Units[0].Error);
    }

    [Fact]
    public void StopFailure_ClearsTheCompletedRows_TA1_27()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1", "x"));
        t.Live(Sub("SubagentStop", "s", T0 + 2, "a1", "x"));

        t.Live(Ev("StopFailure", "s", T0 + Sec));

        Assert.Empty(t.Session("s")!.DoneSubagents!);
    }

    [Fact]
    public void Error_ClearsWhenTheSessionReturnsToWorking_TA1_27()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("StopFailure", "s", T0 + Sec));

        t.Live(Ev("PostToolUse", "s", T0 + Sec + G));      // still inside the grace window: stays humming and keeps the flag
        Assert.True(t.Session("s")!.Error);

        t.Live(Ev("PostToolUse", "s", T0 + Sec + G + 1));
        Assert.Equal(UnitState.Working, t.MainState("s"));
        Assert.False(t.Session("s")!.Error);
    }

    [Fact]
    public void Error_ClearsWhenTheSessionLeaves_ThenReopensClean()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("StopFailure", "s", T0 + Sec));
        t.Live(Ev("SessionEnd", "s", T0 + 2 * Sec));

        t.Live(Ev("PostToolUse", "s", T0 + Min));

        Assert.False(t.Session("s")!.Error);
    }

    [Fact]
    public void MidFileParseFault_RaisesTheSessionError_TA1_27()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));

        t.ApplyFaults(new[] { new ParseFault("s", null), new ParseFault("unknown", null) }, T0 + Sec);

        Assert.True(t.Session("s")!.Error);
        Assert.Null(t.Session("unknown"));
    }

    [Fact]
    public void ParseFaultOfASubagentFile_RaisesThatUnitOnly_AndGoesWithTheUnit()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1", "x"));
        t.Live(Sub("SubagentStart", "s", T0 + 2, "a2", "x"));

        t.ApplyFaults(new[] { new ParseFault("s", "a1") }, T0 + Sec);

        Assert.True(t.Sub("s", "a1")!.Error);
        Assert.False(t.Sub("s", "a2")!.Error);
        Assert.False(t.Session("s")!.Error);

        t.Live(Sub("SubagentStop", "s", T0 + 3, "a1", "x"));
        t.Live(Sub("SubagentStart", "s", T0 + 4, "a1", "x"));
        Assert.False(t.Sub("s", "a1")!.Error);
    }

    [Fact]
    public void SubagentStopWithoutAStart_RaisesError_OnlyWhenTheAgentTypeIsPresent_TA1_27()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));

        t.Live(Sub("SubagentStop", "s", T0 + 1, "v1", null));
        Assert.False(t.Session("s")!.Error);

        t.Live(Sub("SubagentStop", "s", T0 + 2, "ghost", "Explore"));
        Assert.True(t.Session("s")!.Error);
    }

    [Fact]
    public void SubagentStopOfAnAidSeenStarting_IsNotAnError()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Sub("SubagentStart", "s", T0 + 1, "a1", "x"));
        t.Live(Sub("SubagentStop", "s", T0 + 2, "a1", "x"));
        t.Live(Sub("SubagentStop", "s", T0 + 3, "a1", "x"));

        Assert.False(t.Session("s")!.Error);
    }

    [Fact]
    public void LateEventOlderThanSessionEnd_ReopensAndRaisesError_TA1_27()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("SessionEnd", "s", T0 + 10 * Sec));

        t.Live(Ev("PostToolUse", "s", T0 + 5 * Sec));

        Assert.Equal(UnitState.Working, t.MainState("s"));
        Assert.True(t.Session("s")!.Error);
    }

    [Fact]
    public void EventNewerThanSessionEnd_ReopensClean()
    {
        var t = Real();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("SessionEnd", "s", T0 + 10 * Sec));

        t.Live(Ev("PostToolUse", "s", T0 + 20 * Sec));

        Assert.False(t.Session("s")!.Error);
    }
}
