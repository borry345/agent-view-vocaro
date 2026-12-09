using System.Collections.Generic;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Plan 4 task 6 (F16 4·5단계, R46, TA16-15·16·17): session handshake, activity match and the pre-install hint.</summary>
public sealed class HookSilenceMonitorTests
{
    private const long Wait = 30 * Sec;
    private const long Installed = T0;
    private static readonly IReadOnlyList<HookEvent> NoEvents = new List<HookEvent>();

    private static HookSilenceMonitor Monitor(long? installedAt = Installed)
    {
        var m = new HookSilenceMonitor(Timing() with { HandshakeWaitSec = 30, ActivityMatchSec = 30 });
        m.SetInstalledAt(installedAt);
        return m;
    }

    private static ScanBatch Scan(IEnumerable<TranscriptStart>? starts = null, IEnumerable<TranscriptSignal>? signals = null,
                                  IReadOnlyDictionary<string, bool>? headless = null) =>
        new(new List<TokenDelta>(), new List<TranscriptSignal>(signals ?? new List<TranscriptSignal>()),
            new Dictionary<string, string>(), headless ?? new Dictionary<string, bool>(), null, null,
            new List<TranscriptStart>(starts ?? new List<TranscriptStart>()));

    private static IReadOnlyList<HookEvent> Hook(string ev, string sid, long ts) => new[] { Ev(ev, sid, ts) };

    private static TranscriptSignal Tool(SignalKind kind, string sid, long ts, string reference, string? aid = null) =>
        new(sid, aid, ts, kind, reference, kind == SignalKind.ToolOpen ? "Bash" : null);

    // ---- session handshake ----

    [Fact]
    public void ArmedSession_WithNoHookEventAfterTheDeadlinePoll_FailsTheHandshake_TA16_15()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, afterEventPoll: false);

        m.Observe(NoEvents, null, seen + Wait - 1, afterEventPoll: true);
        Assert.False(m.View().Handshake);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);
        Assert.True(m.View().Handshake);
    }

    [Fact]
    public void Deadline_IsMeasuredFromTheObservationTime_NotTheRecordTime_TA16_15()
    {
        var m = Monitor();
        long observed = T0 + Hour;                          // the file head carries an old ts (fork / resume)
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", T0 + Sec) }), observed, afterEventPoll: false);

        m.Observe(NoEvents, null, observed + Sec, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void PastTheDeadline_NoVerdictWithoutAnEventPoll_UntilTheFallbackLimit_T2()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, afterEventPoll: false);

        m.Tick(seen + Wait + (2 * 2 * Sec) - 1);
        Assert.False(m.View().Handshake);

        m.Tick(seen + Wait + (2 * 2 * Sec));
        Assert.True(m.View().Handshake);
    }

    [Fact]
    public void SessionStart_AtAnyTime_IsAHandshakeAck_TA16_15()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(Hook("SessionStart", "s", seen - 5 * Sec), Scan(new[] { new TranscriptStart("s", seen) }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void HookEventOtherThanSessionStart_IsNoFailure_TA16_15()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, false);
        m.Observe(Hook("PostToolUse", "s", seen + Sec), null, seen + Sec, afterEventPoll: true);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void FailedHandshake_ResolvesWhenThatSessionsHookEventArrives_R46()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, false);
        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);
        Assert.True(m.View().Handshake);

        m.Observe(Hook("PostToolUse", "s", seen + Wait + Sec), null, seen + Wait + Sec, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void FailedHandshake_ResolvesWhenALaterNewSessionHandshakeSucceeds_R46()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("a", seen) }), seen, false);
        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);
        Assert.True(m.View().Handshake);

        long later = seen + Wait + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("b", later) }), later, false);
        m.Observe(Hook("SessionStart", "b", later + Sec), null, later + Sec, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void SessionAlreadySeenBeforeItsFileStart_IsNotArmed_B13()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(Hook("SessionStart", "s", seen - Sec), null, seen - Sec, afterEventPoll: true);
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void HeadlessSession_IsNeverArmed_AndGivesNoHint()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("h", seen) }, headless: new Dictionary<string, bool> { ["h"] = true }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Handshake);
        Assert.False(m.View().PreInstallHint);
    }

    [Fact]
    public void GateClosed_DropsWaitingItems()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, false);
        m.GateClosed();

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void SelftestRecords_AreNotHookEvents()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("selftest", seen) }), seen, false);
        m.Observe(Hook("SessionStart", "selftest", seen + Sec), null, seen + Sec, afterEventPoll: true);

        Assert.False(m.View().Handshake);
        Assert.False(m.View().PreInstallHint);
    }

    // ---- pre-install hint ----

    [Fact]
    public void SessionOlderThanTheInstall_GivesTheHintAndIsNotArmed_TA16_17()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("old", Installed - Hour) }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.True(m.View().PreInstallHint);
        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void HintClears_WhenThatSessionsHookEventArrives()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("old", Installed - Hour) }), seen, false);

        m.Observe(Hook("PostToolUse", "old", seen + Sec), null, seen + Sec, afterEventPoll: true);

        Assert.False(m.View().PreInstallHint);
    }

    [Fact]
    public void ActivityOfAnUnknownOriginSessionWithoutHooks_GivesTheHint()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;

        m.Observe(NoEvents, Scan(signals: new[] { Sig(SignalKind.Activity, "mid", seen) }), seen, false);

        Assert.True(m.View().PreInstallHint);
    }

    [Fact]
    public void UnknownInstallTime_TreatsEveryStartedSessionAsPreInstall()
    {
        var m = Monitor(installedAt: null);
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(new[] { new TranscriptStart("s", seen) }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.True(m.View().PreInstallHint);
        Assert.False(m.View().Handshake);
    }

    [Fact]
    public void QuietPreInstallSession_FallsOutOfTheHintAfterT()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Sig(SignalKind.Activity, "mid", seen) }), seen, false);

        m.Tick(seen + T - 1);
        Assert.True(m.View().PreInstallHint);

        m.Tick(seen + T);
        Assert.False(m.View().PreInstallHint);
    }

    // ---- activity match ----

    private static HookSilenceMonitor ArmedAndOpen(out long baseTs)
    {
        var m = Monitor();
        baseTs = T0 + 10 * Sec;
        m.Observe(Hook("SessionStart", "s", baseTs), Scan(new[] { new TranscriptStart("s", baseTs) }), baseTs, false);
        return m;
    }

    [Fact]
    public void ToolCloseWithoutAnyHookEventWithinTheWindow_FailsTheMatch_TA16_16()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1") }),
            seen, false);

        m.Observe(NoEvents, null, seen + Wait - 1, afterEventPoll: true);
        Assert.False(m.View().Activity);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);
        Assert.True(m.View().Activity);
    }

    [Fact]
    public void OpenToolOnly_IsNotCounted_TA16_16()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen, "u1") }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Activity);
    }

    [Theory]
    [InlineData(SignalKind.Denied)]
    [InlineData(SignalKind.Interrupted)]
    public void DeniedOrInterruptedAtTheSameTime_IsNotCounted_TA16_16(SignalKind kind)
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[]
        {
            Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1"), Sig(kind, "s", seen),
        }), seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Activity);
    }

    [Fact]
    public void AHookEventNotOlderThanTheToolOpen_WithinTheWindow_MatchesIt_TA16_16()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1") }),
            seen, false);
        m.Observe(Hook("PermissionRequest", "s", seen - Sec), null, seen + Sec, afterEventPoll: true);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Activity);
    }

    [Fact]
    public void AHookEventOlderThanTheToolOpen_DoesNotMatch()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1") }),
            seen, false);
        m.Observe(Hook("PostToolUse", "s", seen - 2 * Sec), null, seen + Sec, afterEventPoll: true);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.True(m.View().Activity);
    }

    [Fact]
    public void HookEventConsumedBeforeTheToolClose_IsNotRegistered_B13()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(Hook("PostToolUse", "s", seen), null, seen, afterEventPoll: true);

        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1") }),
            seen + Sec, false);
        m.Observe(NoEvents, null, seen + Wait + Sec, afterEventPoll: true);

        Assert.False(m.View().Activity);
    }

    [Fact]
    public void SessionWithNoHookAndNoHandshake_IsNotAMatchTarget()
    {
        var m = Monitor();
        long seen = T0 + 10 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "mid", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "mid", seen, "u1") }),
            seen, false);

        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);

        Assert.False(m.View().Activity);
    }

    [Fact]
    public void FailedMatch_ResolvesWhenThatSessionsHookEventArrives_R46()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1") }),
            seen, false);
        m.Observe(NoEvents, null, seen + Wait, afterEventPoll: true);
        Assert.True(m.View().Activity);

        m.Observe(Hook("PostToolUse", "s", seen + Wait + Sec), null, seen + Wait + Sec, afterEventPoll: true);

        Assert.False(m.View().Activity);
    }

    [Fact]
    public void ActivityMatch_FallbackLimit_WorksWithoutAnEventPoll_T2()
    {
        var m = ArmedAndOpen(out long b);
        long seen = b + 5 * Sec;
        m.Observe(NoEvents, Scan(signals: new[] { Tool(SignalKind.ToolOpen, "s", seen - Sec, "u1"), Tool(SignalKind.ToolClose, "s", seen, "u1") }),
            seen, false);

        m.Tick(seen + Wait + (2 * 2 * Sec));

        Assert.True(m.View().Activity);
    }
}
