using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Assign;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Integration.Tests.Tester;

/// <summary>
/// F19 time flow (TA19-*): the game day is wall-clock based (12 h, first run = day 1), the simulation clock only moves while the
/// app runs, and cooldowns, windows, limits and upgrade durations are wall-clock durations independent of the game day.
/// </summary>
public sealed class F19_TimeTests
{
    private const long DayMs = 12 * World.Hour;

    [Fact]
    public void FirstRun_IsGameDayOne_AndTheDayLengthIsTwelveRealHours()
    {
        using var home = new Home();
        World app = G2Kit.Onboard(home, home.T0);

        Assert.Equal(1, app.Engine.Snapshot().GameDay);
        Assert.Equal(1, app.Save.LastGameDay);
        Assert.Equal(12, app.Data.Timing.GameDayHours);
    }

    [Fact]
    public void GameDay_RisesEveryTwelveRealHours_ExactlyAtTheBoundary()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);

        foreach ((long at, long day) in new[]
                 {
                     (DayMs - 1, 1L), (DayMs, 2L), ((2 * DayMs) - 1, 2L), (2 * DayMs, 3L), (7 * DayMs, 8L),
                 })
        {
            app.Tick(t0 + at);
            Assert.Equal(day, app.Engine.Snapshot().GameDay);
            Assert.Equal(day, app.Save.LastGameDay);
        }
    }

    [Fact]
    public void GameDay_CountsTheOffTimeOnRestart_AndNeverGoesBackWhenTheClockIsEarlier()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        Assert.True(app.Store.Save(app.Save));

        World later = World.Restart(home, t0 + (30 * World.Hour));
        Assert.Equal(3, later.Engine.Snapshot().GameDay);
        Assert.Equal(3, later.Save.LastGameDay);

        // Restart with a clock that is earlier than the last displayed day: the displayed day does not drop.
        World earlier = G2Kit.SaveAndRestart(later, t0 + World.Hour);
        Assert.Equal(3, earlier.Engine.Snapshot().GameDay);
    }

    [Fact]
    public void RunningTimeGap_SimulationDoesNotFlow_ButTheGameDayDoes_AndTheNextTickFlowsAgain()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        long gapMs = app.Data.Timing.GapThresholdSec * 1_000L;
        for (int i = 1; i <= 5; i++)
        {
            app.Tick(t0 + (i * World.Sec));
        }

        long sim = app.Save.SimClockMs;
        Assert.Equal(5 * World.Sec, sim);

        // Just inside the threshold the whole step counts, just past it none of it (sleep or hibernate).
        long at = t0 + (5 * World.Sec);
        at += gapMs - World.Sec;
        app.Tick(at);
        sim += gapMs - World.Sec;
        Assert.Equal(sim, app.Save.SimClockMs);

        at += gapMs + World.Sec;
        app.Tick(at);
        Assert.Equal(sim, app.Save.SimClockMs);

        // A long sleep across the day boundary: the day follows the wall clock, the simulation clock does not move.
        at = t0 + DayMs + World.Min;
        app.Tick(at);
        Assert.Equal(sim, app.Save.SimClockMs);
        Assert.Equal(2, app.Engine.Snapshot().GameDay);

        app.Tick(at + World.Sec);
        Assert.Equal(sim + World.Sec, app.Save.SimClockMs);
    }

    [Fact]
    public void WallClockJumpedForwardWhileMonotonicBarelyMoved_SimulationDoesNotFlow()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        app.Tick(t0 + World.Sec);
        long sim = app.Save.SimClockMs;

        // The user sets the system clock one hour forward: the wall delta is a gap, the monotonic delta is one second.
        app.Clock.Wall = t0 + World.Hour;
        app.Clock.Mono += World.Sec;
        app.Engine.Tick(app.Clock.Wall, app.Clock.Mono);

        Assert.Equal(sim, app.Save.SimClockMs);
    }

    [Fact]
    public void CatchupChronicle_IsInTimeOrder_EachLineCarriesTheGameDayOfItsOwnTime()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        long stop = t0 + World.Hour;
        home.AppendEvent("Stop", "s1", stop);
        app.Pump(stop + (2 * World.Sec));
        app.Save.Dorm.Upgrade = new DormUpgrade(2, t0 + World.Min, 2 * World.Hour);
        Assert.True(app.Store.Save(app.Save));

        // Off: s2 starts and ends in the second game day.
        long g = t0 + (13 * World.Hour);
        home.AppendEvent("UserPromptSubmit", "s2", g);
        home.AppendAssistant("s2", "m1", g + World.Min, 10_000);
        home.AppendEvent("SessionEnd", "s2", g + (2 * World.Min));
        long now = t0 + (30 * World.Hour);
        World second = World.Restart(home, now);

        long threshold = second.Data.Timing.OffDutyThresholdMin * World.Min;
        List<JsonElement> lines = G2Kit.RawChronicle(home);
        Assert.Equal(new[] { "join", "session_start", "dorm_upgrade", "session_end", "absence_summary" },
                     lines.Select(l => l.GetProperty("type").GetString()).ToArray());
        long[] stamps = lines.Select(l => l.GetProperty("ts").GetInt64()).ToArray();
        Assert.Equal(new[] { t0, t0 + World.Sec, t0 + World.Min + (2 * World.Hour), stop + threshold, g + (2 * World.Min) }, stamps);
        Assert.Equal(stamps.OrderBy(s => s).ToArray(), stamps);
        for (int i = 0; i < lines.Count; i++)
        {
            Assert.Equal(((stamps[i] - t0) / DayMs) + 1, lines[i].GetProperty("day").GetInt64());
        }

        Assert.Equal(1, lines[3].GetProperty("day").GetInt64());
        Assert.Equal(2, lines[4].GetProperty("day").GetInt64());
        Assert.Equal(2, second.Save.Dorm.Grade);
        Assert.Null(second.Save.Dorm.Upgrade);
    }

    [Theory]
    [InlineData(-1_000, true)]
    [InlineData(1_000, false)]
    public void DormUpgrade_FinishesAfterItsRealDuration_NotAfterAGameDay(long offsetFromDone, bool stillRunning)
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        app.Save.Economy.Balance = 100_000;
        app.Tick(t0 + World.Min);
        Assert.True(app.Engine.Command(new Command(CommandKinds.StartUpgrade)).Ok);
        DormUpgrade upgrade = app.Save.Dorm.Upgrade!;
        long doneAt = upgrade.StartedAtMs + upgrade.DurationMs;
        Assert.True(upgrade.DurationMs < DayMs, "the first upgrade is shorter than one game day, so a game day based timer would differ");

        World second = G2Kit.SaveAndRestart(app, doneAt + offsetFromDone);

        BandModel model = second.Engine.Snapshot();
        Assert.Equal(stillRunning, model.UpgradeToGrade is not null);
        Assert.Equal(stillRunning ? 1 : 2, model.DormGrade);
        Assert.Equal(!stillRunning, home.ChronicleTypes().Contains("dorm_upgrade"));
    }

    [Theory]
    [InlineData(-1_000, true)]
    [InlineData(1_000, false)]
    public void CheerCooldown_IsOneWallMinute_AcrossARestart(long offsetFromCooldownEnd, bool stillCoolingDown)
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        long cheerAt = t0 + World.Min;
        string unit = StartWorkingSession(app, home, t0, cheerAt);
        app.Tick(cheerAt);
        Assert.Equal(ReactionKind.Normal, Cheer(app, unit));
        long cooldown = app.Data.Interactions.Cheer.CooldownSec * 1_000L;
        Assert.Equal(60_000, cooldown);

        World second = G2Kit.SaveAndRestart(app, cheerAt + cooldown + offsetFromCooldownEnd);

        Assert.Equal(stillCoolingDown ? ReactionKind.Invalid : ReactionKind.Normal, Cheer(second, unit));
    }

    [Fact]
    public void CheerCooldown_IsNotResetByAGameDayChangeInsideTheMinute()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        long cheerAt = t0 + DayMs - (10 * World.Sec);
        string unit = StartWorkingSession(app, home, t0, cheerAt);
        app.Tick(cheerAt);
        Assert.Equal(1, app.Engine.Snapshot().GameDay);
        Assert.Equal(ReactionKind.Normal, Cheer(app, unit));

        // Twenty seconds later the game day is 2 but only thirty wall seconds have passed.
        World second = G2Kit.SaveAndRestart(app, t0 + DayMs + (20 * World.Sec));

        Assert.Equal(2, second.Engine.Snapshot().GameDay);
        Assert.Equal(ReactionKind.Invalid, Cheer(second, unit));
    }

    [Theory]
    [InlineData(-1_000, false)]
    [InlineData(1_000, true)]
    public void BigGiftLimit_IsSixWallHoursSinceTheLastBigGift_AcrossARestart(long offsetFromLimit, bool bigAgain)
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        app.Save.Items["baguette"] = 5;
        long first = t0 + World.Min;
        app.Tick(first);
        Assert.True(app.Engine.Command(new Command(CommandKinds.Gift, "hatsune_miku", "baguette")).Ok);
        Assert.Equal(first, app.Save.LastBigGiftMs["hatsune_miku"]);
        long limit = app.Data.Interactions.Gift.BigCooldownH * World.Hour;
        Assert.Equal(6 * World.Hour, limit);

        World second = G2Kit.SaveAndRestart(app, first + limit + offsetFromLimit);
        second.Save.Items["baguette"] = 5;
        long nowAt = first + limit + offsetFromLimit;
        Assert.True(second.Engine.Command(new Command(CommandKinds.Gift, "hatsune_miku", "baguette")).Ok);

        Assert.Equal(bigAgain ? nowAt : first, second.Save.LastBigGiftMs["hatsune_miku"]);
    }

    [Theory]
    [InlineData(-1_000, true)]
    [InlineData(1_000, false)]
    public void StreakWindow_IsTenWallMinutesFromTheFirstActionOfTheWindow_AcrossARestart(long offsetFromWindowEnd, bool specialPet)
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = G2Kit.Onboard(home, t0);
        long start = t0 + World.Min;
        app.Tick(start);
        int specialAt = app.Data.Interactions.Pet.SpecialAt;
        for (int i = 0; i < specialAt - 1; i++)
        {
            Assert.True(app.Engine.Command(new Command(CommandKinds.Pet, "hatsune_miku")).Ok);
            Assert.Equal(ReactionKind.Normal, app.Engine.Snapshot().LastReaction!.Kind);
        }

        long window = app.Data.Interactions.WindowMin * World.Min;
        Assert.Equal(10 * World.Min, window);

        World second = G2Kit.SaveAndRestart(app, start + window + offsetFromWindowEnd);
        Assert.True(second.Engine.Command(new Command(CommandKinds.Pet, "hatsune_miku")).Ok);

        ReactionKind kind = second.Engine.Snapshot().LastReaction!.Kind;
        Assert.Equal(specialPet, kind is ReactionKind.SpecialLike or ReactionKind.SpecialRefuse);
    }

    // Opens s1 and keeps it working until at (the last hook line is one second before at); returns the main unit id.
    private static string StartWorkingSession(World app, Home home, long t0, long at)
    {
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("PostToolUse", "s1", at - World.Sec, tool: "Bash");
        app.Pump(at);
        Assignment assignment = Assert.Single(app.Engine.Snapshot().Assignments);
        Assert.Equal(UnitState.Working, World.Shown(Assert.Single(app.Engine.Snapshot().Sessions)));
        return UnitIds.MainInstanceId("s1", assignment.AssignSeq);
    }

    private static ReactionKind Cheer(World app, string unit)
    {
        Assert.True(app.Engine.Command(new Command(CommandKinds.Cheer, null, unit)).Ok);
        return app.Engine.Snapshot().LastReaction!.Kind;
    }
}
