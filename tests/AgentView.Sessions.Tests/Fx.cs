using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Sessions;
using AgentView.Core.Types;

namespace AgentView.Sessions.Tests;

/// <summary>Shared fixtures: the default hook_mapping.json / timing.json values and short event builders.</summary>
internal static class Fx
{
    public const long Sec = 1_000;
    public const long Min = 60 * Sec;
    public const long Hour = 60 * Min;
    public const long T = 180 * Min;
    public const long Hum = 60 * Min;
    public const long G = 3 * Sec;
    public const long T0 = 1_700_000_000_000;

    public static HookMappingConfig Mapping() => new(
        1,
        new[]
        {
            new HookRule("SessionStart", null, "meta_only"),
            new HookRule("PermissionRequest", null, "permission_open"),
            new HookRule("PostToolUse", null, "permission_close"),
            new HookRule("PostToolUseFailure", null, "permission_close"),
            new HookRule("Stop", null, "turn_end"),
            new HookRule("SessionEnd", null, "session_end"),
            new HookRule("SubagentStart", null, "unit_add"),
            new HookRule("SubagentStop", null, "unit_remove"),
            new HookRule("Notification", "idle_prompt", "idle_hint"),
        },
        false,
        new[] { "selftest" });

    public static TimingConfig Timing() => new(
        1, 12, 60, 180, 10, 180, 3,
        new PollConfig(2, 3, 3, 30, 30, 1),
        new IngestTiming(7, 7),
        new SaveTiming(10, 60));

    public static SessionTracker Tracker() => new(Mapping(), Timing());

    public static HookEvent Ev(string ev, string sid, long ts, string? aid = null, string? tool = null,
                               string? cwd = null, string? kind = null) =>
        new(ts, ev, sid, aid, tool, cwd, null, kind);

    public static TranscriptSignal Sig(SignalKind kind, string sid, long ts, string? aid = null, string? reference = null) =>
        new(sid, aid, ts, kind, reference);

    public static IReadOnlyList<SessionChange> Live(this SessionTracker tracker, HookEvent ev) =>
        tracker.ApplyEvent(ev, ApplyMode.Live);

    public static IReadOnlyList<SessionChange> LiveSig(this SessionTracker tracker, TranscriptSignal sig) =>
        tracker.ApplySignals(new[] { sig }, ApplyMode.Live);

    public static SessionView? Session(this SessionTracker tracker, string sid) =>
        tracker.View().SingleOrDefault(v => v.Sid == sid);

    public static UnitState MainState(this SessionTracker tracker, string sid) =>
        tracker.Session(sid)?.MainState ?? UnitState.OffDuty;

    public static UnitState Displayed(this SessionTracker tracker, string sid) =>
        tracker.Session(sid)!.Units.Single(u => u.Aid == null).State;

    public static UnitStateView? Sub(this SessionTracker tracker, string sid, string aid) =>
        tracker.Session(sid)?.Units.SingleOrDefault(u => u.Aid == aid);

    public static IReadOnlyList<ChangeKind> Kinds(this IEnumerable<SessionChange> changes) =>
        changes.Select(c => c.Kind).ToList();
}
