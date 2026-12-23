using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>
/// E2E-3: hook gate closed -> hook lines and tokens while closed -> gate reopened, compared with the same history across an app
/// restart (F17, F18, TA18-4: currency, zero xp and absence_summary match; the gate reopen skips the state-only replay).
/// </summary>
public sealed class GateTests
{
    private const long ClosedAt = World.Min;
    private const long ReopenedAt = 31 * World.Min;

    [Fact]
    public void GateReopen_MatchesRestart_CurrencyOnly_NoXp_SameAbsenceSummary_SkipsStateReplay_TA18_4()
    {
        using var gateHome = new Home();
        using var restartHome = new Home();
        long t0 = Math.Min(gateHome.T0, restartHome.T0);

        // Gate path: the app keeps running; Engine.GateClosed while the worker is paused, GateReopened afterwards.
        World gate = Prefix(gateHome, t0, out double xpBefore);
        Assert.Equal(2, gate.Engine.Snapshot().Balance);
        gate.GateClosed(t0 + ClosedAt);
        gate.Tick(t0 + ClosedAt + World.Min);
        Gap(gateHome, t0);
        CatchupReport gateReport = gate.GateReopened(t0 + ReopenedAt);

        // Restart path: same history, but the app exits at the close time and starts again at the reopen time.
        World before = Prefix(restartHome, t0, out double xpBeforeRestart);
        before.Tick(t0 + ClosedAt);
        before.Scheduler.FlushNow();
        Gap(restartHome, t0);
        World restart = World.Restart(restartHome, t0 + ReopenedAt);
        CatchupReport restartReport = restart.LastReport!;

        Assert.Equal(xpBefore, xpBeforeRestart);
        Assert.Equal(4, gateReport.CurrencyCredited);
        Assert.Equal(restartReport.CurrencyCredited, gateReport.CurrencyCredited);
        Assert.Equal(6, gate.Engine.Snapshot().Balance);
        Assert.Equal(restart.Engine.Snapshot().Balance, gate.Engine.Snapshot().Balance);
        Assert.Equal(xpBefore, gate.Save.Characters["hatsune_miku"].Xp);
        Assert.Equal(xpBefore, restart.Save.Characters["hatsune_miku"].Xp);
        Assert.Equal(1, gateReport.AbsenceSessionCount);
        Assert.Equal(restartReport.AbsenceSessionCount, gateReport.AbsenceSessionCount);
        Assert.Equal(restartReport.SessionsClosed, gateReport.SessionsClosed);

        // Same chronicle after the shared prefix (times are relative to the same t0 in both homes).
        List<(string Type, long Ts)> gateLines = gateHome.Chronicle();
        Assert.Equal(restartHome.Chronicle(), gateLines);
        Assert.Contains(gateLines, l => l.Type == "absence_summary");

        // Gate reopen replays only the lines after the cursor (4 gap lines); the restart also replays the 2 lines before it.
        Assert.Equal(4, gateReport.EventsReplayed);
        Assert.Equal(6, restartReport.EventsReplayed);
        Assert.Null(gate.Save.GateClosedAt);
        Assert.Equal(UnitState.Humming, World.Shown(Assert.Single(gate.Engine.Snapshot().Sessions, s => s.Sid == "s1")));
    }

    // s1 opens, 20 000 tokens (2 units), Stop; the turn settles by the Tick fallback so xp is in the save before the gap.
    private static World Prefix(Home home, long t0, out double xp)
    {
        World app = World.FirstRun(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendAssistant("s1", "m1", t0 + (2 * World.Sec), 20_000);
        home.AppendEvent("Stop", "s1", t0 + (5 * World.Sec));
        app.Pump(t0 + (6 * World.Sec));
        app.Tick(t0 + (20 * World.Sec));
        xp = app.Save.Characters["hatsune_miku"].Xp;
        Assert.True(xp > 0);
        return app;
    }

    // While closed: s1 works again (30 000 tokens) and stops; s2 starts and ends entirely inside the gap (10 000 tokens).
    private static void Gap(Home home, long t0)
    {
        long c = t0 + ClosedAt;
        home.AppendEvent("PostToolUse", "s1", c + World.Min, tool: "Bash");
        home.AppendAssistant("s1", "m2", c + (2 * World.Min), 30_000);
        home.AppendEvent("Stop", "s1", c + (3 * World.Min));
        home.AppendEvent("UserPromptSubmit", "s2", c + (4 * World.Min));
        home.AppendAssistant("s2", "m3", c + (5 * World.Min), 10_000);
        home.AppendEvent("SessionEnd", "s2", c + (6 * World.Min));
    }
}
