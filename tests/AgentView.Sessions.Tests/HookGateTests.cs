using System.Linq;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Plan 4 task 5 (F1 5단계, TA1-34): only sessions with a hook event open; the first hook ts is the card boundary.</summary>
public sealed class HookGateTests
{
    [Fact]
    public void TranscriptActivityWithoutAnyHookEvent_OpensNothing_TA1_34()
    {
        var t = Tracker();

        var changes = t.LiveSig(Sig(SignalKind.Activity, "s", T0));

        Assert.Empty(changes);
        Assert.Empty(t.View());
    }

    [Fact]
    public void SubagentFileActivityWithoutAParentHookEvent_OpensNothing_TA1_34()
    {
        var t = Tracker();

        Assert.Empty(t.LiveSig(Sig(SignalKind.Activity, "parent", T0, aid: "a1")));
        Assert.Empty(t.View());
    }

    [Fact]
    public void SessionStartThenActivity_OpensOnTheFirstActivity_TA1_34()
    {
        var t = Tracker();
        Assert.Empty(t.Live(Ev("SessionStart", "s", T0)));
        Assert.Empty(t.View());

        var changes = t.LiveSig(Sig(SignalKind.Activity, "s", T0 + 1));

        Assert.Equal(new[] { ChangeKind.Opened }, changes.Kinds());
    }

    [Fact]
    public void SubagentFileActivity_OpensTheParent_WhenTheParentHasAHookEvent_TA1_34()
    {
        var t = Tracker();
        t.Live(Ev("SessionStart", "parent", T0));

        Assert.Equal(new[] { ChangeKind.Opened }, t.LiveSig(Sig(SignalKind.Activity, "parent", T0 + 1, aid: "a1")).Kinds());
    }

    [Fact]
    public void FirstHookTs_IsTheSmallestSeen_AndIsExposedOnTheView_TA1_39()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0 + 10 * Sec));
        t.Live(Ev("PostToolUse", "s", T0 + 5 * Sec));   // a late-written older line
        t.Live(Ev("PostToolUse", "s", T0 + 20 * Sec));

        Assert.Equal(T0 + 5 * Sec, t.Session("s")!.FirstHookTs);
    }

    [Fact]
    public void SelftestRecords_AreNotHookEvents()
    {
        var t = Tracker();
        t.Live(Ev("SessionStart", "selftest", T0));

        Assert.Empty(t.LiveSig(Sig(SignalKind.Activity, "selftest", T0 + 1)));
    }

    [Fact]
    public void HookSeenSession_ThatClosedByThreshold_StillReopensOnTranscriptActivity()
    {
        var t = Tracker();
        t.Live(Ev("PostToolUse", "s", T0));
        t.Live(Ev("SessionEnd", "s", T0 + Sec));

        Assert.Contains(t.LiveSig(Sig(SignalKind.Activity, "s", T0 + Min)), c => c.Kind == ChangeKind.Opened);
    }
}
