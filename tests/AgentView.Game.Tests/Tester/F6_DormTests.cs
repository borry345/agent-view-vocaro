using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using AgentView.Core.Contracts;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// G3 tester, F6 dorm. dorm.json rows (grade: char_cap / floor_slots / wall_slots / cost / minutes):
/// 1: 2/4/2/-/-, 2: 4/5/3/3000/120, 3: 6/6/4/8000/360, 4: 8/7/4/20000/720, 5: 10/8/5/50000/1440.
/// </summary>
public sealed class F6_DormTests
{
    private static SaveModel SaveAt(long balance, int grade = 1)
    {
        SaveModel save = Fx.Save(balance);
        save.Dorm.Grade = grade;
        return save;
    }

    [Theory]
    [InlineData(1, 2, 4, 2)]
    [InlineData(2, 4, 5, 3)]
    [InlineData(3, 6, 6, 4)]
    [InlineData(4, 8, 7, 4)]
    [InlineData(5, 10, 8, 5)]
    public void GradeRow_CapAndSlotsMatchDataFile(int grade, int cap, int floor, int wall)
    {
        using var g = new G3Rig(SaveAt(0, grade));

        DormGrade row = g.E.State.Economy.CurrentGrade();

        Assert.Equal(grade, row.Grade);
        Assert.Equal(cap, row.CharCap);
        Assert.Equal(floor, row.FloorSlots);
        Assert.Equal(wall, row.WallSlots);
    }

    [Fact]
    public void FirstRunStartGrade_CapAtLeastTwo()
    {
        using var g = new G3Rig(new SaveModel());
        g.E.CompleteOnboarding(g.Wall);
        Assert.Equal(1, g.Snap.DormGrade);
        Assert.True(g.E.State.Economy.CurrentGrade().CharCap >= 2);
    }

    [Fact]
    public void Start_ChargesAtOnce_ShowsInProgress_WithDoneTime()
    {
        using var g = new G3Rig(SaveAt(3_000));
        long start = g.Wall;

        TxResult preview = g.Preview(CommandKinds.StartUpgrade);
        TxResult r = g.Do(CommandKinds.StartUpgrade);

        Assert.True(preview.Ok);
        Assert.Equal(3_000, preview.Cost);
        Assert.True(r.Ok);
        Assert.Equal(0, g.Save.Economy.Balance);
        Assert.Equal(2, g.Snap.UpgradeToGrade);
        Assert.Equal(start + (120 * Fx.Min), g.Snap.UpgradeDoneAtMs);
        Assert.Equal(1, g.Snap.DormGrade);
    }

    [Fact]
    public void Start_OneShort_Refused_BalanceAndStateUnchanged()
    {
        using var g = new G3Rig(SaveAt(2_999));

        TxResult r = g.Do(CommandKinds.StartUpgrade);

        Assert.False(r.Ok);
        Assert.Equal("tx.insufficient_funds", r.ReasonKey);
        Assert.Equal(2_999, g.Save.Economy.Balance);
        Assert.Null(g.Snap.UpgradeToGrade);
    }

    [Fact]
    public void SecondUpgrade_WhileRunning_Refused_NoCharge_AndNoCancelKind()
    {
        using var g = new G3Rig(SaveAt(100_000));
        Assert.True(g.Do(CommandKinds.StartUpgrade).Ok);
        long afterFirst = g.Save.Economy.Balance;
        long? doneAt = g.Snap.UpgradeDoneAtMs;

        TxResult second = g.Do(CommandKinds.StartUpgrade);

        Assert.False(second.Ok);
        Assert.Equal("dorm.busy", second.ReasonKey);
        Assert.Equal(afterFirst, g.Save.Economy.Balance);
        Assert.Equal(doneAt, g.Snap.UpgradeDoneAtMs);
        // No cancel: no such command kind, and unknown kinds are refused without touching the upgrade.
        Assert.DoesNotContain(typeof(CommandKinds).GetFields(BindingFlags.Public | BindingFlags.Static),
                              f => f.Name.Contains("Cancel", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("command.unknown", g.Do("cancel_upgrade").ReasonKey);
        Assert.Equal(2, g.Snap.UpgradeToGrade);
        Assert.Equal(afterFirst, g.Save.Economy.Balance);
    }

    [Fact]
    public void Elapsed_GradeRises_CapAndSlotsFollow_ChronicleDormUpgrade()
    {
        using var g = new G3Rig(SaveAt(3_000));
        g.Do(CommandKinds.StartUpgrade);
        g.Advance(119 * Fx.Min);
        Assert.Equal(1, g.Snap.DormGrade);
        Assert.Equal(2, g.Snap.UpgradeToGrade);
        g.Advance(Fx.Min);

        Assert.Equal(2, g.Snap.DormGrade);
        Assert.Null(g.Snap.UpgradeToGrade);
        Assert.Equal(4, g.E.State.Economy.CurrentGrade().CharCap);
        Assert.Equal(5, g.E.State.Economy.CurrentGrade().FloorSlots);
        Assert.Equal(3, g.E.State.Economy.CurrentGrade().WallSlots);
        Assert.Equal(new[] { "dorm_upgrade" }, g.ChronicleTypes());
        JsonElement line = Fx.Lines(g.Rig.ChroniclePath).Single();
        Assert.Equal(2, line.GetProperty("params").GetProperty("grade").GetInt32());
    }

    [Fact]
    public void AppOff_TimeFlowsOnWallClock_RemainingShrinksByDowntime()
    {
        // Engine 1 starts the upgrade; engine 2 (a restart) over the same save sees the remaining time reduced by the downtime.
        SaveModel save = SaveAt(3_000);
        long start;
        using (var first = new G3Rig(save))
        {
            first.Do(CommandKinds.StartUpgrade);
            start = first.Wall;
        }

        long restartAt = start + (45 * Fx.Min);
        using var rig = new EngineRig(save);
        rig.Engine.Startup(restartAt);
        rig.Engine.Tick(restartAt, 0);

        BandModel snap = rig.Engine.Snapshot();
        Assert.Equal(2, snap.UpgradeToGrade);
        Assert.Equal(start + (120 * Fx.Min), snap.UpgradeDoneAtMs);
        Assert.Equal(75 * Fx.Min, snap.UpgradeDoneAtMs - restartAt);
        Assert.Equal(1, snap.DormGrade);
    }

    [Fact]
    public void AppOffPastDone_CatchupCompletesAtOnce_ChronicleAtCompletionTimeAndGameDay_OrderedWithOtherEvents()
    {
        // Upgrade started 11 h after first run (game day 1), done at 13 h (game day 2, game_day_hours 12); restart at 40 h.
        SaveModel save = SaveAt(0);
        long start = Fx.T0 + (11 * Fx.Hour);
        save.Dorm.Upgrade = new DormUpgrade(2, start, 120 * Fx.Min);
        save.Ingest.EventCursor = new EventCursor("events-2023-11-14.jsonl", 500, null, null);
        long done = start + (120 * Fx.Min);
        long now = Fx.T0 + (40 * Fx.Hour);
        using var dir = new TempDirectory();
        var events = new PollEvents(new[]
        {
            Fx.Ev("UserPromptSubmit", "E1", Fx.T0 + (12 * Fx.Hour), cwd: @"C:\work"),
            Fx.Ev("SessionEnd", "E1", Fx.T0 + (12 * Fx.Hour) + (30 * Fx.Min)),
            Fx.Ev("UserPromptSubmit", "L1", Fx.T0 + (14 * Fx.Hour), cwd: @"C:\work"),
        });
        var engine = new Engine(Fx.Data, save, Fx.PathsIn(dir), events, new FakeTranscripts(), new FakeFlusher(), new Random(1));
        string chronicle = Fx.PathsIn(dir).ChroniclePath;

        engine.Startup(now);
        engine.Tick(now, 0);

        Assert.Equal(2, engine.Snapshot().DormGrade);
        Assert.Null(engine.Snapshot().UpgradeToGrade);
        Assert.Equal(4, engine.State.Economy.CurrentGrade().CharCap);
        List<JsonElement> lines = Fx.Lines(chronicle);
        JsonElement dorm = lines.Single(l => l.GetProperty("type").GetString() == "dorm_upgrade");
        Assert.Equal(done, dorm.GetProperty("ts").GetInt64());
        Assert.Equal(2, dorm.GetProperty("day").GetInt64());
        string[] types = lines.Select(l => l.GetProperty("type").GetString()!).ToArray();
        // Sessions that began and ended while the app was off collapse into absence_summary (F18); the dorm line is ordered with it by ts.
        Assert.Contains("absence_summary", types);
        long[] ts = lines.Select(l => l.GetProperty("ts").GetInt64()).ToArray();
        Assert.Equal(ts.OrderBy(t => t).ToArray(), ts);
        Assert.True(Array.IndexOf(types, "dorm_upgrade") < Array.IndexOf(types, "absence_summary"));
    }

    private sealed class PollEvents : IEventSource
    {
        private readonly IReadOnlyList<HookEvent> _events;

        public PollEvents(IReadOnlyList<HookEvent> events) => _events = events;

        public EventCursor Cursor { get; set; } = new("events-2023-11-14.jsonl", 0, null, null);

        public IEnumerable<HookEvent> ReplayAll(EventCursor until) => Array.Empty<HookEvent>();

        public IReadOnlyList<HookEvent> Poll() => _events;

        public int Prune(long nowMs, int retentionDays, EventCursor savedCursor) => 0;
    }

    [Fact]
    public void TopGrade_NoFurtherUpgrade()
    {
        using var g = new G3Rig(SaveAt(10_000_000, 5));

        TxResult p = g.Preview(CommandKinds.StartUpgrade);
        TxResult r = g.Do(CommandKinds.StartUpgrade);

        Assert.False(p.Ok);
        Assert.Equal("dorm.max_grade", p.ReasonKey);
        Assert.False(r.Ok);
        Assert.Equal(10_000_000, g.Save.Economy.Balance);
        Assert.Null(g.Snap.UpgradeToGrade);
    }

    [Fact]
    public void NoMaterialFieldsAnywhere_OnlyCurrencyAndTime()
    {
        string[] names = typeof(DormGrade).GetProperties().Select(p => p.Name)
            .Concat(typeof(DormUpgrade).GetProperties().Select(p => p.Name)).ToArray();
        Assert.DoesNotContain(names, n => n.Contains("Material", StringComparison.OrdinalIgnoreCase)
                                           || n.Contains("Ingredient", StringComparison.OrdinalIgnoreCase)
                                           || n.Contains("Resource", StringComparison.OrdinalIgnoreCase));
        // The data file rows carry exactly these keys (dorm.json): nothing for materials.
        foreach (System.Text.Json.Nodes.JsonNode? row in AgentView.Data.DataFiles.ReadDefaultNode("dorm.json")["grades"]!.AsArray())
        {
            Assert.Equal(new[] { "char_cap", "floor_slots", "grade", "upgrade_cost", "upgrade_duration_min", "wall_slots" },
                         row!.AsObject().Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
        }
    }

    [Fact]
    public void WhileUpgrading_RecruitFurnitureAndTargetedActionsStillWork()
    {
        SaveModel save = Fx.Save(100_000, "hatsune_miku", "kagamine_rin");
        save.Dorm.Grade = 1;
        using var g = new G3Rig(save);
        g.Open("A");
        Assert.True(g.Do(CommandKinds.StartUpgrade).Ok);
        Assert.NotNull(g.Snap.UpgradeToGrade);

        // Grade 1 cap is 2 and the roster is full, so recruiting is refused for the cap, not for the upgrade.
        Assert.Equal("recruit.roster_full", g.Do(CommandKinds.Recruit, target: "kagamine_len").ReasonKey);
        Assert.True(g.Do(CommandKinds.BuyFurniture, target: "sofa").Ok);
        Assert.True(g.Do(CommandKinds.BuyItem, target: "baguette", qty: 2).Ok);
        Assert.True(g.Do(CommandKinds.Talk, "hatsune_miku").Ok);
        Assert.True(g.Do(CommandKinds.Pet, "kagamine_rin").Ok);
        Assert.True(g.Do(CommandKinds.Snack, "hatsune_miku").Ok);
        Assert.True(g.Do(CommandKinds.Cheer, target: g.MainUnitId("A")).Ok);
        Assert.NotNull(g.Snap.UpgradeToGrade);
    }

    [Fact]
    public void WhileUpgrading_RecruitWorksWhenCapAllows()
    {
        SaveModel save = Fx.Save(100_000, "hatsune_miku", "kagamine_rin");
        save.Dorm.Grade = 2; // cap 4
        using var g = new G3Rig(save);
        Assert.True(g.Do(CommandKinds.StartUpgrade).Ok);

        Assert.True(g.Do(CommandKinds.Recruit, target: "kagamine_len").Ok);
        Assert.NotNull(g.Snap.UpgradeToGrade);
    }

    [Fact]
    public void GradeTable_ReadFromDataFile_NotCode()
    {
        using var dir = new TempDirectory();
        string json = G3.Edited("dorm.json", n =>
        {
            System.Text.Json.Nodes.JsonNode row2 = n["grades"]!.AsArray()[1]!;
            row2["char_cap"] = 3;
            row2["upgrade_cost"] = 1111;
            row2["upgrade_duration_min"] = 7;
        });
        GameData data = G3.DataWith(dir, "dorm.json", json);
        SaveModel save = SaveAt(1_111);
        using var g = new G3Rig(save, data);

        TxResult r = g.Do(CommandKinds.StartUpgrade);
        Assert.True(r.Ok);
        Assert.Equal(1_111, r.Cost);
        Assert.Equal(g.Wall + (7 * Fx.Min), g.Snap.UpgradeDoneAtMs);
        g.Advance(7 * Fx.Min);
        Assert.Equal(2, g.Snap.DormGrade);
        Assert.Equal(3, g.E.State.Economy.CurrentGrade().CharCap);
    }
}
