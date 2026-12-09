using System.Linq;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Sessions.Tests;

/// <summary>The two events added to the mapping: SessionStart is meta only, StopFailure ends the turn (F1).</summary>
public sealed class HookMetaTests
{
    private static SessionTracker Tracker()
    {
        GameData data = AgentView.Data.GameDataLoader.Load(string.Empty).Data;
        return new SessionTracker(data.HookMapping, data.Timing);
    }

    private static HookEvent Ev(string ev, long ts) => new(ts, ev, "s", null, null, null, null, null);

    [Fact]
    public void SessionStart_NeitherOpensASessionNorWakesAHummingOne_TA1_24()
    {
        SessionTracker tracker = Tracker();
        Assert.Empty(tracker.ApplyEvent(Ev("SessionStart", 1_000), ApplyMode.Live));
        Assert.Empty(tracker.View());

        tracker.ApplyEvent(Ev("PostToolUse", 2_000), ApplyMode.Live);
        tracker.ApplyEvent(Ev("Stop", 3_000), ApplyMode.Live);
        Assert.Empty(tracker.ApplyEvent(Ev("SessionStart", 60_000), ApplyMode.Live));
        Assert.Equal(UnitState.Humming, tracker.View().Single().MainState);
    }

    [Fact]
    public void StopFailure_EndsTheTurn()
    {
        SessionTracker tracker = Tracker();
        tracker.ApplyEvent(Ev("PostToolUse", 2_000), ApplyMode.Live);
        tracker.ApplyEvent(Ev("StopFailure", 3_000), ApplyMode.Live);

        Assert.Equal(UnitState.Humming, tracker.View().Single().MainState);
    }
}
