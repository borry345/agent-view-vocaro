using System;
using System.Linq;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests;

/// <summary>Plan 6 (docs/tech/5.2 Engine rows, 5.4): what Engine.Snapshot fills for the card band — Effects, OnLeave, ExitCause,
/// AskContents, SessionTokens, HookSilence — and the ingest paths that feed them (F13·F15·F22, R42·R44·R46).</summary>
public sealed class EngineBandTests
{
    private const string Cwd = @"C:\work\alpha";

    private static EngineRig Rig(params string[] roster)
    {
        var rig = new EngineRig(Fx.Save(0, roster));
        rig.Engine.Tick(Fx.T0, 0);
        return rig;
    }

    private static void Ev(EngineRig rig, string ev, string sid, long ts, string? cwd = null) =>
        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev(ev, sid, ts, cwd: cwd) }));

    [Fact]
    public void TurnCompleted_LeavesCompleteEffect_ForCompleteEffectSec_Then_Pruned()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        Ev(rig, "Stop", "A", Fx.T0 + (10 * Fx.Sec));

        SessionEffect fx = Assert.Single(rig.Engine.Snapshot().Effects!);
        long since = rig.Engine.Snapshot().Sessions.Single().Units.Single(u => u.Aid is null).StateSinceTs;
        Assert.Equal("A", fx.Sid);
        Assert.Equal("complete", fx.Effect.Kind);
        Assert.Equal(since, fx.Effect.BaseStateSinceMs);
        Assert.Equal(fx.Effect.StartMs + (Fx.Data.Timing.CompleteEffectSec * Fx.Sec), fx.Effect.UntilMs);

        rig.Engine.Tick(fx.Effect.UntilMs + 1, 1);
        Assert.Empty(rig.Engine.Snapshot().Effects!);
    }

    [Fact]
    public void Assign_GivesTheSessionAnotherCharacter_AndSwapsWithItsHolder()
    {
        using EngineRig rig = Rig("hatsune_miku", "kagamine_rin", "kasane_teto");
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        Ev(rig, "UserPromptSubmit", "B", Fx.T0 + (2 * Fx.Sec), Cwd);
        string? Of(string sid) => rig.Engine.Snapshot().Assignments.Single(a => a.Sid == sid).CharId;
        string first = Of("A")!;
        string second = Of("B")!;
        string free = new[] { "hatsune_miku", "kagamine_rin", "kasane_teto" }.Single(c => c != first && c != second);

        Assert.True(rig.Engine.Command(new Command("assign", free, "A")).Ok);
        Assert.Equal((free, second), (Of("A"), Of("B")));

        Assert.True(rig.Engine.Command(new Command("assign", second, "A")).Ok);
        Assert.Equal((second, free), (Of("A"), Of("B")));
        Assert.Equal(second, rig.Save.SessionLinks["A"].CharId);
        Assert.Equal(free, rig.Save.SessionLinks["B"].CharId);

        Assert.False(rig.Engine.Command(new Command("assign", "nobody", "A")).Ok);
        Assert.False(rig.Engine.Command(new Command("assign", first, "gone")).Ok);
    }

    [Fact]
    public void NoTurnCompleted_NoEffect()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);

        Assert.Empty(rig.Engine.Snapshot().Effects!);
    }

    [Fact]
    public void OnLeave_FromSave_IsExposed()
    {
        using EngineRig rig = Rig("hatsune_miku", "kagamine_rin");
        rig.Save.OnLeave.Add("kagamine_rin");

        Assert.Equal(new[] { "kagamine_rin" }, rig.Engine.Snapshot().OnLeave);
    }

    [Fact]
    public void ClosedWhileWorking_RecentlyClosed_CarriesUnplugged_R42()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        rig.Engine.Ingest(Fx.Batch(agentExits: new[] { new AgentExit("A", 99, Fx.T0 + (5 * Fx.Sec)) }));
        rig.Engine.Tick(Fx.T0 + (5 * Fx.Sec) + Fx.G + 1, 2);

        ClosedSessionView closed = Assert.Single(rig.Engine.Snapshot().RecentlyClosed!);
        Assert.Equal(ExitCause.Unplugged, closed.ExitCause);
    }

    [Fact]
    public void ClosedByEnd_RecentlyClosed_IsNormal()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        Ev(rig, "SessionEnd", "A", Fx.T0 + (3 * Fx.Sec));

        Assert.Equal(ExitCause.Normal, Assert.Single(rig.Engine.Snapshot().RecentlyClosed!).ExitCause);
    }

    [Fact]
    public void ParseFault_SetsSessionError_R44()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        rig.Engine.Ingest(Fx.Batch(faults: new[] { new ParseFault("A", null) }));

        Assert.True(rig.Engine.Snapshot().Sessions.Single().Error);
    }

    [Fact]
    public void LiveDeltas_AreSummedPerSession_ForOpenSessions()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", Fx.T0 + (2 * Fx.Sec), 1_000), Fx.Delta("A", Fx.T0 + (3 * Fx.Sec), 500, "s1") }));

        Assert.Equal(1_500, rig.Engine.Snapshot().SessionTokens!["A"]);
    }

    [Fact]
    public void SessionTokens_DroppedWhenSessionCloses()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        rig.Engine.Ingest(Fx.Batch(deltas: new[] { Fx.Delta("A", Fx.T0 + (2 * Fx.Sec), 1_000) }));
        Ev(rig, "SessionEnd", "A", Fx.T0 + (3 * Fx.Sec));

        Assert.False(rig.Engine.Snapshot().SessionTokens!.ContainsKey("A"));
    }

    [Fact]
    public void AskContents_KeptLatestPerUnit_RemovedOnAskClose()
    {
        using EngineRig rig = Rig();
        Ev(rig, "UserPromptSubmit", "A", Fx.T0 + Fx.Sec, Cwd);
        var q1 = new AskContent("A", null, "t1", new[] { new AskQuestion("one?", new[] { "a", "b" }) });
        var q2 = new AskContent("A", null, "t2", new[] { new AskQuestion("two?", new[] { "c" }) });
        rig.Engine.Ingest(Fx.Batch(askContents: new[] { q1, q2 }));

        Assert.Equal(q2, rig.Engine.Snapshot().AskContents!["A|"]);

        rig.Engine.Ingest(Fx.Batch(signals: new[] { Fx.Sig(SignalKind.AskClose, "A", Fx.T0 + (5 * Fx.Sec)) with { Ref = "t2" } }));
        Assert.False(rig.Engine.Snapshot().AskContents!.ContainsKey("A|"));
    }

    [Fact]
    public void HookSilence_Handshake_FailsWhenNoSessionStartEverArrives_R46()
    {
        using EngineRig rig = Rig();
        rig.Engine.SetHookInstalledAt(Fx.T0 - Fx.Hour);
        Assert.NotNull(rig.Engine.Snapshot().HookSilence);
        Assert.False(rig.Engine.Snapshot().HookSilence!.Handshake);

        rig.Engine.Ingest(Fx.Batch(starts: new[] { new TranscriptStart("B", Fx.T0 + Fx.Sec) }, eventPolled: true));
        rig.Engine.Tick(Fx.T0 + Fx.Hour, 3);

        Assert.True(rig.Engine.Snapshot().HookSilence!.Handshake);
    }

    [Fact]
    public void HookSilence_Handshake_Acked_WhenSessionStartArrives()
    {
        using EngineRig rig = Rig();
        rig.Engine.SetHookInstalledAt(Fx.T0 - Fx.Hour);
        rig.Engine.Ingest(Fx.Batch(starts: new[] { new TranscriptStart("B", Fx.T0 + Fx.Sec) }, eventPolled: true));
        Ev(rig, "SessionStart", "B", Fx.T0 + (2 * Fx.Sec), Cwd);
        rig.Engine.Tick(Fx.T0 + Fx.Hour, 3);

        Assert.False(rig.Engine.Snapshot().HookSilence!.Handshake);
    }
}
