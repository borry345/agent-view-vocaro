using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests.Tester;

/// <summary>F14 save acceptance criteria exercised over a fake home (TA14-*). No window; SaveStore and World only.</summary>
public sealed class F14_SaveTests
{
    private static SaveStore NewStore() => new(new FakeClock(1_700_000_000_000), new FileMover(), 0);

    private static string Bak(Home h) => SaveStore.BakPathOf(h.Paths.SavePath);

    private static string[] Files(Home h, string pattern) =>
        Directory.GetFiles(Path.GetDirectoryName(h.Paths.SavePath)!, pattern);

    [Fact]
    public void RichSave_RoundTripsEveryListedFieldGroup_AndSurvivesAnAppRestart()
    {
        using var home = new Home();
        long b = home.T0 - World.Hour;
        SaveModel original = G2Kit.Rich(b);
        byte[] bytes = G2Kit.WriteSave(home.Paths, original);

        // One JSON file with an integer version field.
        JsonObject tree = Assert.IsType<JsonObject>(JsonNode.Parse(bytes));
        Assert.Equal(4, tree["save_version"]!.GetValue<int>());
        foreach (string key in new[] { "economy", "roster", "favorites", "characters", "dorm", "furniture", "items", "session_links",
                                       "null_sessions", "folder_regulars", "cheer_cooldowns", "last_big_gift_ms", "streaks",
                                       "ingest", "settings", "tucked", "on_leave", "hook", "first_run_ms", "last_game_day", "sim_clock_ms" })
        {
            Assert.True(tree.ContainsKey(key), "save.json is missing the key " + key);
        }

        // Null sessions hold id, cwd and start time only (no token field).
        JsonObject nullSession = Assert.IsType<JsonObject>(tree["null_sessions"]![0]);
        Assert.Equal(new[] { "cwd", "sid", "started_at" }, nullSession.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal));

        LoadResult loaded = NewStore().Load(home.Paths);
        Assert.Equal(LoadStatus.Ok, loaded.Status);
        Assert.Equal(G2Kit.Json(original), G2Kit.Json(loaded.Save!));

        // The same save through a real app start: the snapshot shows the restored game state.
        World app = World.Restart(home, home.T0);
        BandModel model = app.Engine.Snapshot();
        Assert.Equal(777, model.Balance);
        Assert.Equal(2, model.DormGrade);
        Assert.Equal(3, model.UpgradeToGrade);
        Assert.Equal(new[] { "kagamine_rin", "hatsune_miku" }, model.FavoriteOrder);
        Assert.Equal("join_order", model.SortKey);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, model.Roster.Select(r => r.CharId));
        CharacterView rin = Assert.Single(model.Characters!, c => c.CharId == "kagamine_rin");
        Assert.Equal("Starlight", rin.DisplayName);
        Assert.Equal(1.25, rin.Xp);
        CharacterView miku = Assert.Single(model.Characters!, c => c.CharId == "hatsune_miku");
        Assert.Equal(33.5, miku.Xp);
        Assert.Equal(4, model.Items!["baguette"]);
        Assert.Equal(new[] { "f1", "f2", "f3", "f4" }, model.Furniture!.Select(f => f.Iid));
        Assert.Contains(model.Furniture!, f => f.Iid == "f2" && f.Placed is null);
        Assert.Contains(model.Furniture!, f => f.Iid == "f3" && f.OwnerChar == "kagamine_rin");
        Assert.True(app.Save.Settings.BandStowed);
        Assert.False(app.Save.Settings.Tooltip);
        Assert.Equal(new[] { "kagamine_rin" }, app.Save.OnLeave);
        Assert.True(app.Save.Settings.Autostart);
        Assert.True(app.Save.Hook.Installed);
        Assert.Equal("kagamine_rin", app.Save.FolderRegulars["demo"]);
        Assert.Equal(b + 50_000, app.Save.LastBigGiftMs["hatsune_miku"]);
        Assert.Equal(3, app.Save.Streaks["hatsune_miku"]["pet"].Count);
        Assert.Equal(300, app.Save.Ingest.SeenIds["msg_1"].Total);
        Assert.Single(app.Save.NullSessions, n => n.Sid == "s9");

        // A flush after the restart keeps every top-level key that was in the file.
        app.Scheduler.FlushNow();
        JsonObject after = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllBytes(home.Paths.SavePath)));
        foreach (string key in tree.Select(p => p.Key))
        {
            Assert.True(after.ContainsKey(key), "key lost after restart flush: " + key);
        }
    }

    [Fact]
    public void ValidSave_RefreshesTheBackupFromTheValidatedSave_OverwritingTheOlderBackup()
    {
        using var home = new Home();
        long b = home.T0 - World.Hour;
        byte[] first = G2Kit.WriteSave(home.Paths, G2Kit.Rich(b));
        File.WriteAllBytes(Bak(home), Encoding.UTF8.GetBytes("{\"stale\": true}"));

        LoadResult loaded = NewStore().Load(home.Paths);

        Assert.Equal(LoadStatus.Ok, loaded.Status);
        Assert.Equal(first, File.ReadAllBytes(Bak(home)));
        Assert.Equal(first, File.ReadAllBytes(home.Paths.SavePath));
    }

    [Fact]
    public void TruncatedSave_RestoresFromBackup_BackupBytesProtected_CorruptCopyKept_LoggedAsWarning()
    {
        using var home = new Home();
        AppLog.Init(home.Paths.LogDir, new FakeClock(home.T0));
        long b = home.T0 - World.Hour;
        SaveModel good = G2Kit.Rich(b);
        byte[] goodBytes = G2Kit.WriteSave(home.Paths, good);
        File.WriteAllBytes(Bak(home), goodBytes);
        byte[] broken = goodBytes.Take(goodBytes.Length / 2).ToArray();
        File.WriteAllBytes(home.Paths.SavePath, broken);

        LoadResult loaded = NewStore().Load(home.Paths);

        Assert.Equal(LoadStatus.Restored, loaded.Status);
        Assert.Equal(SaveStore.NoticeRestored, loaded.NoticeKey);
        Assert.Equal(G2Kit.Json(good), G2Kit.Json(loaded.Save!));
        Assert.Equal(goodBytes, File.ReadAllBytes(Bak(home)));
        Assert.Equal(goodBytes, File.ReadAllBytes(home.Paths.SavePath));
        string corrupt = Assert.Single(Files(home, "save.corrupt-*"));
        Assert.Equal(broken, File.ReadAllBytes(corrupt));
        string log = File.ReadAllText(Path.Combine(home.Paths.LogDir, AppLog.FileName));
        Assert.Contains("[WARN]", log);
        Assert.Contains("Save restored from backup", log);
    }

    [Fact]
    public void SchemaInvalidSave_ParsesAsJsonButFailsValidation_RestoresFromBackup_BackupNotOverwritten()
    {
        using var home = new Home();
        long b = home.T0 - World.Hour;
        byte[] goodBytes = G2Kit.WriteSave(home.Paths, G2Kit.Rich(b));
        File.WriteAllBytes(Bak(home), goodBytes);
        JsonObject tree = Assert.IsType<JsonObject>(JsonNode.Parse(goodBytes));
        tree.Remove("economy");
        byte[] invalid = Encoding.UTF8.GetBytes(tree.ToJsonString());
        File.WriteAllBytes(home.Paths.SavePath, invalid);

        LoadResult loaded = NewStore().Load(home.Paths);

        Assert.Equal(LoadStatus.Restored, loaded.Status);
        Assert.Equal(777, loaded.Save!.Economy.Balance);
        Assert.Equal(goodBytes, File.ReadAllBytes(Bak(home)));
        Assert.Equal(invalid, File.ReadAllBytes(Assert.Single(Files(home, "save.corrupt-*"))));
    }

    [Fact]
    public void SaveAndBackupBothInvalid_FreshStartWithNotice_BothCorruptFilesKept_ThenOnboardingProceeds()
    {
        using var home = new Home();
        AppLog.Init(home.Paths.LogDir, new FakeClock(home.T0));
        Directory.CreateDirectory(Path.GetDirectoryName(home.Paths.SavePath)!);
        byte[] badSave = Encoding.UTF8.GetBytes("{\"save_version\": 1, nope");
        byte[] badBak = Encoding.UTF8.GetBytes("not json at all");
        File.WriteAllBytes(home.Paths.SavePath, badSave);
        File.WriteAllBytes(Bak(home), badBak);

        LoadResult loaded = NewStore().Load(home.Paths);

        Assert.Equal(LoadStatus.Fresh, loaded.Status);
        Assert.Null(loaded.Save);
        Assert.Equal(SaveStore.NoticeCorruptFresh, loaded.NoticeKey);
        Assert.Equal(badSave, File.ReadAllBytes(Assert.Single(Files(home, "save.corrupt-*"))));
        Assert.Equal(badBak, File.ReadAllBytes(Assert.Single(Files(home, "save.bak.corrupt-*"))));
        Assert.False(File.Exists(home.Paths.SavePath));
        string log = File.ReadAllText(Path.Combine(home.Paths.LogDir, AppLog.FileName));
        Assert.Contains("[WARN]", log);
        Assert.Contains("fresh start", log);

        // The fresh start is the onboarding state: the first run proceeds from nothing.
        World app = World.FirstRun(home, home.T0);
        Assert.True(app.Save.Onboarded);
        Assert.Equal(new[] { "join" }, home.ChronicleTypes());
    }

    [Fact]
    public void InvalidSaveWithoutBackup_FreshStartWithNotice_CorruptFileKept()
    {
        using var home = new Home();
        Directory.CreateDirectory(Path.GetDirectoryName(home.Paths.SavePath)!);
        byte[] bad = Encoding.UTF8.GetBytes("[1, 2");
        File.WriteAllBytes(home.Paths.SavePath, bad);

        LoadResult loaded = NewStore().Load(home.Paths);

        Assert.Equal(LoadStatus.Fresh, loaded.Status);
        Assert.Equal(SaveStore.NoticeCorruptFresh, loaded.NoticeKey);
        Assert.Equal(bad, File.ReadAllBytes(Assert.Single(Files(home, "save.corrupt-*"))));
    }

    [Fact]
    public void OrphanCharacterAndFurniture_AndUnknownFields_SurviveAnAppRestartAndSave()
    {
        using var home = new Home();
        long b = home.T0 - World.Hour;
        SaveModel model = G2Kit.Rich(b);
        model.Roster.Add(new SaveRosterMember { CharId = "ghost_char", JoinSeq = 3, JoinedAt = b, SkinId = "default" });
        model.Characters["ghost_char"] = new SaveCharacterState { Mood = 10, Affection = 2, Xp = 5 };
        model.Furniture.Add(new SaveFurnitureItem { Iid = "f9", DefId = "ghost_desk", Placed = null });
        byte[] bytes = G2Kit.WriteSave(home.Paths, model);
        JsonObject tree = Assert.IsType<JsonObject>(JsonNode.Parse(bytes));
        tree["future_field"] = "keep me";
        File.WriteAllBytes(home.Paths.SavePath, Encoding.UTF8.GetBytes(tree.ToJsonString()));

        World app = World.Restart(home, home.T0);
        BandModel snapshot = app.Engine.Snapshot();
        Assert.DoesNotContain(snapshot.Characters!, c => c.CharId == "ghost_char");
        Assert.DoesNotContain(snapshot.Furniture!, f => f.DefId == "ghost_desk");
        app.Save.Economy.Balance += 1;
        Assert.True(app.Store.Save(app.Save));

        JsonObject after = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllBytes(home.Paths.SavePath)));
        Assert.Contains(after["roster"]!.AsArray(), n => n!["char_id"]!.GetValue<string>() == "ghost_char");
        Assert.Contains(after["furniture"]!.AsArray(), n => n!["def_id"]!.GetValue<string>() == "ghost_desk");
        Assert.NotNull(after["characters"]!["ghost_char"]);
        Assert.Equal("keep me", after["future_field"]!.GetValue<string>());
        Assert.Equal(778, after["economy"]!["balance"]!.GetValue<long>());
    }

    [Fact]
    public void SaveFromANewerVersion_IsNotTouched_NoBackupOverwrite_SaveRefused()
    {
        using var home = new Home();
        long b = home.T0 - World.Hour;
        byte[] good = G2Kit.WriteSave(home.Paths, G2Kit.Rich(b));
        byte[] older = Encoding.UTF8.GetBytes("{\"older\": true}");
        File.WriteAllBytes(Bak(home), older);
        JsonObject tree = Assert.IsType<JsonObject>(JsonNode.Parse(good));
        tree["save_version"] = 999;
        byte[] newer = Encoding.UTF8.GetBytes(tree.ToJsonString());
        File.WriteAllBytes(home.Paths.SavePath, newer);

        SaveStore store = NewStore();
        LoadResult loaded = store.Load(home.Paths);

        Assert.Equal(LoadStatus.TooNew, loaded.Status);
        Assert.Equal(SaveStore.NoticeTooNew, loaded.NoticeKey);
        Assert.Null(loaded.Save);
        Assert.Equal(newer, File.ReadAllBytes(home.Paths.SavePath));
        Assert.Equal(older, File.ReadAllBytes(Bak(home)));
        Assert.False(store.Save(G2Kit.Rich(b)));
        Assert.Equal(newer, File.ReadAllBytes(home.Paths.SavePath));
        Assert.Empty(Files(home, "save.corrupt-*"));
    }

    [Fact]
    public void ClockTurnedBack_ElapsedIsZero_SimClockAndGameDayDoNotMove_FutureStampsClampedToNow()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = World.FirstRun(home, t0);
        for (int i = 1; i <= 10; i++)
        {
            app.Tick(t0 + (i * World.Min));
        }

        long simBefore = app.Save.SimClockMs;
        Assert.True(simBefore > 0, "control: running ticks advance the simulation clock");
        long dayBefore = app.Save.LastGameDay;
        long now = t0 + (10 * World.Min);

        // The wall clock jumps two hours back while the monotonic clock still moves one second forward.
        long back = now - (2 * World.Hour);
        app.Clock.Wall = back;
        app.Clock.Mono += World.Sec;
        app.Engine.Tick(back, app.Clock.Mono);

        Assert.Equal(simBefore, app.Save.SimClockMs);
        Assert.Equal(dayBefore, app.Save.LastGameDay);
        Assert.Equal(dayBefore, app.Engine.Snapshot().GameDay);

        // Stamps in the future of the turned back clock are clamped to it and never give a negative elapsed time.
        app.Save.LastBigGiftMs["hatsune_miku"] = back + World.Hour;
        app.Save.CheerCooldowns["x#m1"] = back + World.Hour;
        app.Clock.Mono += World.Sec;
        app.Engine.Tick(back + World.Sec, app.Clock.Mono);
        Assert.True(app.Save.LastBigGiftMs["hatsune_miku"] <= back + World.Sec);
        Assert.True(app.Save.CheerCooldowns["x#m1"] <= back + World.Sec);
    }

    [Fact]
    public void NoUndo_UnknownCommandsRefused_AndALaterSaveWinsOverTheBackupAtRestart()
    {
        using var home = new Home();
        long t0 = home.T0;
        home.AppendEvent("AgentviewSelfTest", "selftest", t0 - World.Sec);
        World app = World.FirstRun(home, t0);
        Assert.True(app.Store.Save(app.Save));
        app.Save.Economy.Balance = 50;
        Assert.True(app.Store.Save(app.Save));

        foreach (string kind in new[] { "undo", "revert", "rollback", "restore" })
        {
            TxResult result = app.Engine.Command(new Command(kind));
            Assert.False(result.Ok);
        }

        Assert.Equal(50, app.Engine.Snapshot().Balance);
        World second = World.Restart(home, t0 + World.Min);
        Assert.Equal(50, second.Engine.Snapshot().Balance);
        Assert.Equal("default", Assert.Single(second.Save.Roster).SkinId);
    }

    [Fact]
    public void FirstRunBeforeAnyEventFileExists_SavedFile_PassesItsOwnValidation_OnTheNextLoad()
    {
        // Onboarding in the app runs the hook self test first, which leaves an event line behind; this is the case where the
        // events folder is still empty when the baseline is taken (event_cursor.file = null).
        using var home = new Home();
        World app = World.FirstRun(home, home.T0);
        Assert.True(app.Store.Save(app.Save));

        LoadResult loaded = NewStore().Load(home.Paths);

        Assert.Equal(LoadStatus.Ok, loaded.Status);
    }
}
