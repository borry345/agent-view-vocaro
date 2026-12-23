using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>Stage 2 additions (PM decisions A1-A7): PrevState, DisplayState, RegularCwdKey, SetFavorites, ObserveScan,
/// headless turn-end fallback and the I2 signal contract (AskClose pairing, double TurnEnd, sid "").</summary>
public sealed class SessionTrackerStage2Tests
{
    private const string S = "s1";

    private static SessionTracker HeadlessTracker(bool fallback)
    {
        HookMappingConfig mapping = Mapping() with { HeadlessTurnEndFallback = fallback };
        var tracker = new SessionTracker(mapping, Timing());
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.ObserveScan(new Dictionary<string, string>(), new Dictionary<string, bool> { [S] = true });
        return tracker;
    }

    [Fact]
    public void Closed_StateIsOffDuty_PrevStateIsPreviousMainState_A1()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PermissionRequest", S, T0, tool: "Bash"));

        SessionChange closed = Assert.Single(tracker.Live(Ev("SessionEnd", S, T0 + 1)));

        Assert.Equal(UnitState.OffDuty, closed.State);
        Assert.Equal(UnitState.Permission, closed.PrevState);
    }

    [Fact]
    public void DisplayState_HummingWithWorkingSub_IsWorking_OtherwiseMainState_A2()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        Assert.Equal(UnitState.Working, tracker.Session(S)!.DisplayState);

        tracker.Live(Ev("Stop", S, T0 + 1));
        tracker.Live(Ev("SubagentStart", S, T0 + 2, aid: "a1"));
        SessionView humming = tracker.Session(S)!;
        Assert.Equal(UnitState.Humming, humming.MainState);
        Assert.Equal(UnitState.Working, humming.DisplayState);

        tracker.Live(Ev("PermissionRequest", S, T0 + 3, aid: "a1", tool: "Bash"));
        Assert.Equal(UnitState.Humming, tracker.Session(S)!.DisplayState);
    }

    [Fact]
    public void Release_RegularCwdKey_RealWithKey_Else_Null_A3()
    {
        var assigner = new Assigner(new AssignableChar[] { new("hatsune_miku", 1) }, Array.Empty<Favorite>(), new Dictionary<string, string>());
        assigner.OnOpened("real", @"C:\work\a", T0, AssignOrigin.LiveNew);
        assigner.OnOpened("null", @"C:\work\b", T0, AssignOrigin.LiveNew);

        Assert.Equal(FolderKeys.CwdKey(@"C:\work\a"), assigner.OnClosed("real", T0 + 1).RegularCwdKey);
        Assert.Null(assigner.OnClosed("null", T0 + 2).RegularCwdKey);

        assigner.OnOpened("nocwd", string.Empty, T0 + 3, AssignOrigin.LiveNew);
        Release noCwd = assigner.OnClosed("nocwd", T0 + 4);
        Assert.Equal("hatsune_miku", noCwd.CharId);
        Assert.Null(noCwd.RegularCwdKey);
    }

    [Fact]
    public void SetFavorites_ReplacesList_A5()
    {
        var assigner = new Assigner(new AssignableChar[] { new("hatsune_miku", 1), new("kagamine_rin", 2) },
                                    new[] { new Favorite("hatsune_miku", 1) }, new Dictionary<string, string>());

        assigner.SetFavorites(new[] { new Favorite("kagamine_rin", 5) });

        Assert.Equal("kagamine_rin", assigner.OnOpened("s1", @"C:\work\a", T0, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void ObserveScan_FixesFirstCwd_SetsHeadless_DoesNotOpen_A6()
    {
        SessionTracker tracker = Tracker();
        tracker.ObserveScan(new Dictionary<string, string> { [S] = @"C:\work\scan" }, new Dictionary<string, bool> { [S] = true });
        Assert.Empty(tracker.View());

        tracker.Live(Ev("PreToolUse", S, T0, cwd: @"C:\work\hook"));
        tracker.ObserveScan(new Dictionary<string, string> { [S] = @"C:\work\later" }, new Dictionary<string, bool>());

        SessionView view = tracker.Session(S)!;
        Assert.Equal(@"C:\work\scan", view.Cwd);
        Assert.True(view.Headless);
    }

    [Fact]
    public void HeadlessFallbackOn_TurnEndAloneHums_HumBaseIsSignalTs_A6()
    {
        SessionTracker tracker = HeadlessTracker(fallback: true);

        IReadOnlyList<SessionChange> changes = tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min));

        // F1 5단계 (TA1-20): a headless-fallback / idle_prompt turn end from working is a normal completion.
        Assert.Equal(new[] { ChangeKind.TurnEnd, ChangeKind.State, ChangeKind.TurnCompleted }, changes.Kinds());
        Assert.Equal(T0 + Min, changes[0].Ts);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));
        tracker.Tick(T0 + Min + Hum);
        Assert.Equal(UnitState.Bored, tracker.MainState(S));
    }

    [Fact]
    public void HeadlessFallbackOff_TurnEndAloneStaysWorking_A6()
    {
        SessionTracker tracker = HeadlessTracker(fallback: false);

        Assert.Empty(tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min)));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void HeadlessFallbackOn_NonHeadlessSession_StaysWorking_A6()
    {
        var tracker = new SessionTracker(Mapping() with { HeadlessTurnEndFallback = true }, Timing());
        tracker.Live(Ev("PreToolUse", S, T0));

        Assert.Empty(tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min)));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void TurnEndTwiceInOneTurn_IsHarmless_A7()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min));
        tracker.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min + 5));

        IReadOnlyList<SessionChange> changes = tracker.Live(Ev("Notification", S, T0 + 2 * Min, kind: "idle_prompt"));
        Assert.Single(changes, c => c.Kind == ChangeKind.TurnEnd);
        Assert.Equal(UnitState.Humming, tracker.MainState(S));

        SessionTracker headless = HeadlessTracker(fallback: true);
        IReadOnlyList<SessionChange> first = headless.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min));
        IReadOnlyList<SessionChange> second = headless.LiveSig(Sig(SignalKind.TurnEnd, S, T0 + Min + 5));
        Assert.Single(first, c => c.Kind == ChangeKind.TurnEnd);
        Assert.Empty(second);
    }

    [Fact]
    public void AskClose_WithoutMatchingOpenAsk_IsIgnored_A7()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("PreToolUse", S, T0));
        Assert.Empty(tracker.LiveSig(Sig(SignalKind.AskClose, S, T0 + 1, reference: "other")));

        tracker.LiveSig(Sig(SignalKind.AskOpen, S, T0 + 2, reference: "ask1"));
        Assert.Empty(tracker.LiveSig(Sig(SignalKind.AskClose, S, T0 + 3, reference: "tool9")));
        Assert.Empty(tracker.LiveSig(Sig(SignalKind.AskClose, S, T0 + 4)));
        Assert.Equal(UnitState.Asking, tracker.MainState(S));
        Assert.Equal(T0 + 2, tracker.Session(S)!.LastEventTs);

        tracker.LiveSig(Sig(SignalKind.AskClose, S, T0 + 5, reference: "ask1"));
        Assert.Equal(UnitState.Working, tracker.MainState(S));
    }

    [Fact]
    public void EmptySid_FromParseFailure_IsIgnored_A7()
    {
        SessionTracker tracker = Tracker();

        Assert.Empty(tracker.Live(Ev("PreToolUse", string.Empty, T0)));
        Assert.Empty(tracker.LiveSig(Sig(SignalKind.Activity, string.Empty, T0)));
        tracker.ObserveScan(new Dictionary<string, string> { [string.Empty] = @"C:\x" }, new Dictionary<string, bool>());
        Assert.Empty(tracker.View());
        Assert.False(tracker.HasSessions);
    }

    [Fact]
    public void SessionView_UnitsKeepNumbers_AfterStage2()
    {
        SessionTracker tracker = Tracker();
        tracker.Live(Ev("SubagentStart", S, T0, aid: "a1"));

        Assert.Equal(new[] { 1, 2 }, tracker.Session(S)!.Units.Select(u => u.UnitNumber));
    }
}
