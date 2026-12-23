using System.Linq;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>E2E-2: save -> app off -> hook lines and transcript records while off -> restart catch-up (F18, TA2-8, TA18-1, TA18-2).</summary>
public sealed class RestartCatchupTests
{
    private const long T = 180 * World.Min;

    [Fact]
    public void RestartWhileSessionContinues_SameCharacterAndSeq_CutAtNow_OneSessionStart_TA2_8()
    {
        using var home = new Home();
        long t0 = home.T0;
        World first = World.FirstRun(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("PostToolUse", "s1", t0 + (2 * World.Sec), tool: "Bash");
        first.Pump(t0 + (3 * World.Sec));
        Assert.True(first.Store.Save(first.Save));

        // While the app is off: one more hook line and 30 000 tokens of the same session.
        home.AppendEvent("PostToolUse", "s1", t0 + (10 * World.Min), tool: "Bash");
        home.AppendAssistant("s1", "m1", t0 + (11 * World.Min), 30_000);
        long now = t0 + (20 * World.Min);
        World second = World.Restart(home, now);

        Assert.Equal(LoadStatus.Ok, second.Loaded.Status);
        CatchupReport report = second.LastReport!;
        Assert.Equal(3, report.EventsReplayed);
        Assert.Equal(0, report.SessionsClosed);
        Assert.Equal(3, report.CurrencyCredited);
        BandModel model = second.Engine.Snapshot();
        Assert.Equal(3, model.Balance);
        SessionView view = Assert.Single(model.Sessions);
        Assert.Equal("s1", view.Sid);
        Assert.Equal(UnitState.Working, World.Shown(view));
        Assignment resumed = Assert.Single(model.Assignments);
        Assert.Equal(("s1", "hatsune_miku", 1, (long?)now), (resumed.Sid, resumed.CharId, resumed.AssignSeq, resumed.CutAtMs));
        Assert.Equal(now, second.Save.SessionLinks["s1"].CutAt);
        Assert.Equal(new[] { ("join", t0), ("session_start", t0 + World.Sec) }, home.Chronicle());
    }

    [Fact]
    public void ClosedByThresholdWhileOff_ThenNewActivity_ReopensWithNewSeq_SessionEndAtStopPlusT_TA18_1_TA18_2()
    {
        using var home = new Home();
        long t0 = home.T0;
        World first = World.FirstRun(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("Stop", "s1", t0 + (2 * World.Sec));
        first.Pump(t0 + (3 * World.Sec));
        Assert.True(first.Store.Save(first.Save));

        // Off for four hours: past T after the Stop, then the same sid becomes active again.
        long again = t0 + (4 * World.Hour);
        home.AppendEvent("PostToolUse", "s1", again, tool: "Bash");
        long now = again + World.Min;
        World second = World.Restart(home, now);

        CatchupReport report = second.LastReport!;
        Assert.Equal(3, report.EventsReplayed);
        Assert.Equal(1, report.SessionsClosed);
        BandModel model = second.Engine.Snapshot();
        Assert.Equal(new Assignment("s1", "hatsune_miku", now, 2, now), Assert.Single(model.Assignments));
        Assert.Equal(UnitState.Working, World.Shown(Assert.Single(model.Sessions)));
        Assert.Equal(
            new[] { ("join", t0), ("session_start", t0 + World.Sec), ("session_end", t0 + (2 * World.Sec) + T), ("session_start", now) },
            home.Chronicle());
        Assert.True(second.Save.SessionLinks["s1"].StartRecorded);
        Assert.Equal(2, second.Save.SessionLinks["s1"].AssignSeq);
    }
}
