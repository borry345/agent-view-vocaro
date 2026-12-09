using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;
using AgentView.Save;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>E2E-4: SaveStore.Save -> app restart with Load -> same snapshot; a corrupted save.json -> Restored from the backup (F14).</summary>
public sealed class SaveRoundTripTests
{
    [Fact]
    public void SaveThenRestart_SnapshotMatches_ThenCorruptSave_RestoredFromBackup_TA14_1()
    {
        using var home = new Home();
        long t0 = home.T0;
        World first = World.FirstRun(home, t0);
        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendAssistant("s1", "m1", t0 + (2 * World.Sec), 25_000);
        home.AppendEvent("PermissionRequest", "s1", t0 + (3 * World.Sec), tool: "Bash");
        long savedAt = t0 + (4 * World.Sec);
        first.Pump(savedAt);
        Assert.Equal(new[] { "join", "session_start", "first_wait" }, home.ChronicleTypes());
        BandModel before = first.Engine.Snapshot();
        Assert.Equal(2, before.Balance);
        Assert.Equal(UnitState.Permission, World.Shown(Assert.Single(before.Sessions)));
        Assert.True(first.Store.Save(first.Save));

        World second = World.Restart(home, savedAt);
        Assert.Equal(LoadStatus.Ok, second.Loaded.Status);
        BandModel after = second.Engine.Snapshot();
        Assert.Equal(Persistent(before), Persistent(after));
        Assert.Equal(Json(before.Sessions), Json(after.Sessions));

        // The restart resumed s1 (same character and seq, cut = start time); nothing else about the assignment changed.
        Assignment resumed = Assert.Single(after.Assignments);
        Assignment original = Assert.Single(before.Assignments);
        Assert.Equal(original with { CutAtMs = savedAt }, resumed);
        Assert.Equal(new[] { "join", "session_start", "first_wait" }, home.ChronicleTypes());

        // Both files exist after a successful load (the load refreshed the backup). Break save.json only.
        Assert.True(File.Exists(SaveStore.BakPathOf(home.Paths.SavePath)));
        File.WriteAllBytes(home.Paths.SavePath, Encoding.UTF8.GetBytes("{\"save_version\": 1, broken"));

        World third = World.Restart(home, savedAt + World.Sec);
        Assert.Equal(LoadStatus.Restored, third.Loaded.Status);
        Assert.Equal(SaveStore.NoticeRestored, third.Loaded.NoticeKey);
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(home.Paths.SavePath)!, "save.corrupt-*"));
        Assert.Equal(Persistent(before), Persistent(third.Engine.Snapshot()));
    }

    // Snapshot fields that live in the save (sessions and assignments are rebuilt by catch-up and compared separately).
    private static string Persistent(BandModel m) => Json(new
    {
        m.Balance,
        m.DormGrade,
        m.Comfort,
        m.Roster,
        m.FavoriteOrder,
        m.SortKey,
        m.UpgradeToGrade,
        m.UpgradeDoneAtMs,
        m.Characters,
        m.Furniture,
        m.Items,
        m.GameDay,
        m.RecruitCandidates,
    });

    private static string Json(object value) => JsonSerializer.Serialize(value);
}
