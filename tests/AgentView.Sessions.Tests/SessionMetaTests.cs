using System.Linq;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Plan 4 task 1 (F1): empty agent_type filter, per-session metadata, current tool (R48), dwell time and pending tool.</summary>
public sealed class SessionMetaTests
{
    private static HookEvent Typed(string ev, string sid, long ts, string aid, string? agentType, string? tool = null) =>
        new(ts, ev, sid, aid, tool, null, null, null, AgentType: agentType);

    [Fact]
    public void EmptyAgentType_SubagentStart_MakesNoUnit_TA1_23()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));

        var changes = t.Live(Typed("SubagentStart", "s", T0 + Sec, "a1", ""));

        Assert.Empty(changes);
        Assert.DoesNotContain(t.Session("s")!.Units, u => u.Aid != null);
    }

    [Fact]
    public void EmptyAgentType_Events_DoNotExtendTheBoredTimer_TA1_23()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("Stop", "s", T0 + Sec));
        t.Live(Typed("SubagentStart", "s", T0 + Hum, "a1", ""));
        t.Live(Typed("PostToolUse", "s", T0 + Hum, "a1", null, "Read"));
        t.Live(Typed("SubagentStop", "s", T0 + Hum, "a1", ""));

        t.Tick(T0 + Sec + Hum);

        Assert.Equal(UnitState.Bored, t.MainState("s"));
    }

    [Fact]
    public void ToolEventOfUnregisteredAid_DoesNotRefreshTimers()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("Stop", "s", T0 + Sec));

        t.Live(Ev("PostToolUse", "s", T0 + Hum, "ghost", "Read"));
        t.Tick(T0 + Sec + Hum);

        Assert.Equal(UnitState.Bored, t.MainState("s"));
    }

    [Fact]
    public void NullAgentType_SubagentStart_StillMakesAUnit_TA1_23()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Typed("SubagentStart", "s", T0 + Sec, "a1", null));

        Assert.Equal(2, t.Sub("s", "a1")!.UnitNumber);
    }

    [Fact]
    public void SubagentStart_CarriesAgentTypeToTheUnit()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Typed("SubagentStart", "s", T0 + Sec, "a1", "Explore"));

        Assert.Equal("Explore", t.Sub("s", "a1")!.AgentType);
    }

    [Fact]
    public void HostPid_KeepsTheLatestNonNull_AlsoFromSubagentEvents()
    {
        var t = Tracker();
        t.Live(new HookEvent(T0, "PostToolUse", "s", null, null, null, null, null, HostPid: 10));
        t.Live(new HookEvent(T0 + 1, "PostToolUse", "s", null, null, null, null, null, HostPid: null));
        Assert.Equal(10, t.Session("s")!.HostPid);

        t.Live(new HookEvent(T0 + 2, "SubagentStart", "s", "a1", null, null, null, null, HostPid: 20, AgentType: "x"));
        Assert.Equal(20, t.Session("s")!.HostPid);
    }

    [Fact]
    public void SessionStart_StoresTheTitle_WithoutOpening_TA1_24()
    {
        var data = AgentView.Data.GameDataLoader.Load(string.Empty).Data;
        var t = new AgentView.Core.Sessions.SessionTracker(data.HookMapping, data.Timing);

        var changes = t.Live(new HookEvent(T0, "SessionStart", "s", null, null, null, null, null, SessionTitle: "my work"));
        Assert.Empty(changes);
        Assert.Empty(t.View());

        t.Live(Ev("PostToolUse", "s", T0 + Sec));
        Assert.Equal("my work", t.Session("s")!.SessionTitle);
    }

    [Fact]
    public void CurrentTool_IsTheLatestOpenTool_AndFallsBackWhenItCloses_R48()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.LiveSig(new TranscriptSignal("s", null, T0 + 1, SignalKind.ToolOpen, "u1", "Read"));
        t.LiveSig(new TranscriptSignal("s", null, T0 + 2, SignalKind.ToolOpen, "u2", "Bash"));
        Assert.Equal("Bash", t.Session("s")!.Units[0].CurrentTool);

        t.LiveSig(new TranscriptSignal("s", null, T0 + 3, SignalKind.ToolClose, "u2", null));
        Assert.Equal("Read", t.Session("s")!.Units[0].CurrentTool);

        t.LiveSig(new TranscriptSignal("s", null, T0 + 4, SignalKind.ToolClose, "u1", null));
        Assert.Null(t.Session("s")!.Units[0].CurrentTool);
    }

    [Fact]
    public void CurrentTool_IsPerUnit_AndClearedWhenTheUnitLeaves_R48()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Typed("SubagentStart", "s", T0 + 1, "a1", "Explore"));
        t.LiveSig(new TranscriptSignal("s", "a1", T0 + 2, SignalKind.ToolOpen, "u1", "Grep"));
        Assert.Equal("Grep", t.Sub("s", "a1")!.CurrentTool);
        Assert.Null(t.Session("s")!.Units[0].CurrentTool);

        t.Live(Typed("SubagentStop", "s", T0 + 3, "a1", "Explore"));
        t.Live(Typed("SubagentStart", "s", T0 + 4, "a1", "Explore"));
        Assert.Null(t.Sub("s", "a1")!.CurrentTool);
    }

    [Fact]
    public void CurrentTool_IsClearedAtTurnEnd_R48()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.LiveSig(new TranscriptSignal("s", null, T0 + 1, SignalKind.ToolOpen, "u1", "Read"));
        t.Live(Ev("Stop", "s", T0 + 2));

        Assert.Null(t.Session("s")!.Units[0].CurrentTool);
    }

    [Fact]
    public void StateSinceTs_MovesOnlyWhenTheStateChanges()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        Assert.Equal(T0, t.Session("s")!.Units[0].StateSinceTs);

        t.Live(Ev("PostToolUse", "s", T0 + 5 * Sec));
        Assert.Equal(T0, t.Session("s")!.Units[0].StateSinceTs);

        t.Live(Ev("PermissionRequest", "s", T0 + 6 * Sec, tool: "Bash"));
        Assert.Equal(T0 + 6 * Sec, t.Session("s")!.Units[0].StateSinceTs);
    }

    [Fact]
    public void PendingTool_IsTheLatestPermissionToolWhileOneIsOpen()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        Assert.Null(t.Session("s")!.Units[0].PendingTool);

        t.Live(Ev("PermissionRequest", "s", T0 + 1, tool: "Bash"));
        t.Live(Ev("PermissionRequest", "s", T0 + 2, tool: "Edit"));
        Assert.Equal("Edit", t.Session("s")!.Units[0].PendingTool);

        t.Live(Ev("PostToolUse", "s", T0 + 3, tool: "Edit"));
        Assert.Equal("Bash", t.Session("s")!.Units[0].PendingTool);

        t.Live(Ev("PostToolUse", "s", T0 + 4, tool: "Bash"));
        Assert.Null(t.Session("s")!.Units[0].PendingTool);
    }
}
