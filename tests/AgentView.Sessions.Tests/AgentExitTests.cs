using System.Linq;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Plan 4 task 4 (F1, R42, TA1-26·31): a vanished agent process closes its session after the grace period.</summary>
public sealed class AgentExitTests
{
    private static AgentExit Exit(string sid, long at) => new(sid, 100, at);

    private static AgentView.Core.Sessions.SessionTracker Open(string sid, long ts)
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", sid, ts));
        return t;
    }

    [Fact]
    public void WorkingSession_ClosesAsUnpluggedAfterG_AtTheDetectionTime_TA1_26()
    {
        var t = Open("s", T0);
        long d = T0 + 10 * Sec;
        Assert.Empty(t.ApplyAgentExits(new[] { Exit("s", d) }, d));

        Assert.DoesNotContain(t.Tick(d + G - 1), c => c.Kind == ChangeKind.Closed);
        var closed = t.Tick(d + G).Single(c => c.Kind == ChangeKind.Closed);

        Assert.Equal(ExitCause.Unplugged, closed.ExitCause);
        Assert.Equal(d, closed.Ts);
        Assert.Equal(UnitState.Working, closed.PrevState);
        Assert.Empty(t.View());
    }

    [Theory]
    [InlineData("Stop")]
    public void HummingSession_ClosesAsNormal_TA1_26(string ev)
    {
        var t = Open("s", T0);
        t.Live(Ev(ev, "s", T0 + Sec));
        long d = T0 + 10 * Sec;
        t.ApplyAgentExits(new[] { Exit("s", d) }, d);

        var closed = t.Tick(d + G).Single(c => c.Kind == ChangeKind.Closed);

        Assert.Equal(ExitCause.Normal, closed.ExitCause);
        Assert.Equal(d, closed.Ts);
        Assert.Equal(UnitState.Humming, closed.PrevState);
    }

    [Fact]
    public void PermissionAndAsking_CloseAsUnplugged()
    {
        var t = Open("p", T0);
        t.Live(Ev("PermissionRequest", "p", T0 + 1, tool: "Bash"));
        t.Live(Ev("PostToolUse", "a", T0));
        t.LiveSig(Sig(SignalKind.AskOpen, "a", T0 + 1, reference: "r"));
        long d = T0 + 5 * Sec;
        t.ApplyAgentExits(new[] { Exit("p", d), Exit("a", d) }, d);

        var closed = t.Tick(d + G).Where(c => c.Kind == ChangeKind.Closed).ToList();

        Assert.Equal(2, closed.Count);
        Assert.All(closed, c => Assert.Equal(ExitCause.Unplugged, c.ExitCause));
    }

    [Fact]
    public void SessionEndInsideG_ClosesNormally_AndNothingFiresLater_TA1_26()
    {
        var t = Open("s", T0);
        long d = T0 + 10 * Sec;
        t.ApplyAgentExits(new[] { Exit("s", d) }, d);

        var end = t.Live(Ev("SessionEnd", "s", d + Sec));
        Assert.Equal(ExitCause.Normal, end.Single(c => c.Kind == ChangeKind.Closed).ExitCause ?? ExitCause.Normal);

        Assert.Empty(t.Tick(d + 10 * Sec));
    }

    [Fact]
    public void HookEventNewerThanTheDetectionInsideG_CancelsTheExit_TA1_26()
    {
        var t = Open("s", T0);
        long d = T0 + 10 * Sec;
        t.ApplyAgentExits(new[] { Exit("s", d) }, d);

        t.Live(Ev("PostToolUse", "s", d + 1));

        Assert.DoesNotContain(t.Tick(d + 10 * Sec), c => c.Kind == ChangeKind.Closed);
        Assert.Equal(UnitState.Working, t.MainState("s"));
    }

    [Fact]
    public void HookEventOlderThanTheDetection_DoesNotCancel()
    {
        var t = Open("s", T0);
        long d = T0 + 10 * Sec;
        t.ApplyAgentExits(new[] { Exit("s", d) }, d);

        t.Live(Ev("PostToolUse", "s", d - 1));

        Assert.Contains(t.Tick(d + G), c => c.Kind == ChangeKind.Closed);
    }

    [Fact]
    public void ExitReportedAfterGHasPassed_ClosesAtOnce()
    {
        var t = Open("s", T0);
        long d = T0 + 10 * Sec;

        var changes = t.ApplyAgentExits(new[] { Exit("s", d) }, d + 5 * Sec);

        Assert.Equal(d, changes.Single(c => c.Kind == ChangeKind.Closed).Ts);
    }

    [Fact]
    public void ExitOfUnknownOrClosedSession_IsIgnored()
    {
        var t = Open("s", T0);
        t.Live(Ev("SessionEnd", "s", T0 + 1));

        Assert.Empty(t.ApplyAgentExits(new[] { Exit("s", T0 + 2), Exit("nobody", T0 + 2) }, T0 + 20 * Sec));
    }

    [Fact]
    public void AfterAnExitClose_OlderOrEqualActivityDoesNotReopen_TA1_31()
    {
        var t = Open("s", T0);
        long d = T0 + 10 * Sec;
        t.ApplyAgentExits(new[] { Exit("s", d) }, d);
        t.Tick(d + G);

        Assert.Empty(t.Live(Ev("PostToolUse", "s", d - 1)));
        Assert.Empty(t.Live(Ev("PostToolUse", "s", d)));
        Assert.Empty(t.LiveSig(Sig(SignalKind.Activity, "s", d - 1)));
        Assert.Empty(t.View());

        var reopen = t.Live(Ev("PostToolUse", "s", d + 1));
        Assert.Contains(reopen, c => c.Kind == ChangeKind.Opened);
    }

    [Fact]
    public void AfterASessionEndClose_AnOlderEventStillReopens_AsBefore()
    {
        var t = Open("s", T0);
        t.Live(Ev("SessionEnd", "s", T0 + 10 * Sec));

        Assert.Contains(t.Live(Ev("PostToolUse", "s", T0 + 5 * Sec)), c => c.Kind == ChangeKind.Opened);
    }

    [Fact]
    public void SessionHoldingAStop_StillClosesAsUnplugged()
    {
        var t = Open("s", T0);
        t.Live(new HookEvent(T0 + 1, "SubagentStart", "s", "a1", null, null, null, null, AgentType: "x"));
        t.Live(new HookEvent(T0 + 2, "Stop", "s", null, null, null, null, null, BgSubagents: 1));
        long d = T0 + 10 * Sec;
        t.ApplyAgentExits(new[] { Exit("s", d) }, d);

        var closed = t.Tick(d + G).Single(c => c.Kind == ChangeKind.Closed);

        Assert.Equal(ExitCause.Unplugged, closed.ExitCause);
    }
}
