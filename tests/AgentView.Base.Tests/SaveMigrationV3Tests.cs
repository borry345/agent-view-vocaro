using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>F14 save v3 (TA14-6 step ① scope, TA14-8, TA14-9, TA14-12).</summary>
public sealed class SaveMigrationV3Tests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FakeClock _clock = new(TestSupport.FixedWallMs);
    private readonly Paths _paths;

    public SaveMigrationV3Tests()
    {
        _paths = TestSupport.PathsIn(_temp);
        Directory.CreateDirectory(_paths.AppDataDir);
    }

    public void Dispose() => _temp.Dispose();

    private SaveStore NewStore() => new(_clock, new FileMover(), retryMs: 0);

    private static JsonObject OldSave(int version, string? settings, bool onboarded = true)
    {
        string settingsPart = settings is null ? string.Empty : ", \"settings\": " + settings;
        return JsonNode.Parse(
            "{ \"save_version\": " + version + ", \"first_run_ms\": 5, \"onboarded\": " + (onboarded ? "true" : "false")
            + ", \"economy\": { \"balance\": 1234, \"token_remainder\": 7 }"
            + ", \"roster\": [ { \"char_id\": \"hatsune_miku\", \"join_seq\": 1 } ]"
            + ", \"furniture\": [ { \"iid\": \"f1\", \"def_id\": \"desk_basic\", \"placed\": { \"slot_type\": \"floor\", \"index\": 0 }, \"owner_char\": null, \"is_default\": true } ]"
            + ", \"my_extra\": { \"keep\": 1 }" + settingsPart + " }")!.AsObject();
    }

    private const string V1Settings =
        "{ \"sort_key\": \"name\", \"overlay\": false, \"scale\": 3, \"band_pos\": { \"screen_name\": \"D1\", \"x\": 1, \"y\": 2 }, \"band_hidden\": true, \"autostart\": false }";

    private const string V2Settings =
        "{ \"sort_key\": \"name\", \"overlay\": false, \"band_pos\": { \"screen_name\": \"D1\", \"x\": 100, \"y\": 900 }, \"band_locked\": true, \"hints_shown\": [], \"export_desktop\": false }";

    private byte[] Write(string path, JsonObject tree)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(tree.ToJsonString());
        File.WriteAllBytes(path, bytes);
        return bytes;
    }

    private static string[] Strings(JsonNode node) => node.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    [Fact]
    public void CurrentVersion_Is4_AndNewModelMatches()
    {
        Assert.Equal(4, SaveMigrations.CurrentVersion);
        Assert.Equal(SaveMigrations.CurrentVersion, new SaveModel().SaveVersion);
    }

    [Fact]
    public void V2_To_V3_TA14_8()
    {
        JsonObject result = SaveMigrations.Migrate(OldSave(2, V2Settings));
        JsonObject settings = result["settings"]!.AsObject();

        Assert.Equal(4, (int)result["save_version"]!);
        Assert.False(settings.ContainsKey("overlay"));
        Assert.Equal("sessions_only", (string)settings["bar_scope"]!);
        Assert.Equal("title", (string)settings["label_source"]!);
        Assert.True((bool)settings["tooltip"]!);
        Assert.Empty(result["tucked"]!["chars"]!.AsArray());
        Assert.Empty(result["tucked"]!["null_sids"]!.AsArray());
        Assert.Empty(result["on_leave"]!.AsArray());
        Assert.Equal(1, (int)result["my_extra"]!["keep"]!);
    }

    [Fact]
    public void V2_To_V3_UsesDataDefaults()
    {
        JsonObject result = SaveMigrations.Migrate(OldSave(2, V2Settings), new SaveDefaults("everyone", "folder", false));

        Assert.Equal("everyone", (string)result["settings"]!["bar_scope"]!);
        Assert.Equal("folder", (string)result["settings"]!["label_source"]!);
        Assert.False((bool)result["settings"]!["tooltip"]!);
    }

    [Fact]
    public void V2_BandPosDropped_LockKept_TA14_12()
    {
        JsonObject settings = SaveMigrations.Migrate(OldSave(2, V2Settings))["settings"]!.AsObject();

        Assert.Null(settings["band_pos"]);
        Assert.False((bool)settings["band_stowed"]!);
        Assert.True((bool)settings["band_locked"]!);
    }

    [Fact]
    public void Onboarded_GetsIdleCardHintExactlyOnce()
    {
        string withHint = "{ \"hints_shown\": [ \"onboarding_idle_card\" ] }";

        Assert.Equal(new[] { "onboarding_idle_card" }, Strings(SaveMigrations.Migrate(OldSave(2, V2Settings))["settings"]!["hints_shown"]!));
        Assert.Equal(new[] { "onboarding_idle_card" }, Strings(SaveMigrations.Migrate(OldSave(2, withHint))["settings"]!["hints_shown"]!));
    }

    [Fact]
    public void NotOnboarded_GetsNoHint()
    {
        Assert.Empty(SaveMigrations.Migrate(OldSave(2, V2Settings, onboarded: false))["settings"]!["hints_shown"]!.AsArray());
    }

    [Fact]
    public void V1_RunsBothSteps_FurnitureAndEconomyUntouched_TA14_6()
    {
        JsonObject original = OldSave(1, V1Settings);

        JsonObject result = SaveMigrations.Migrate(original.DeepClone().AsObject());
        JsonObject settings = result["settings"]!.AsObject();

        Assert.Equal(4, (int)result["save_version"]!);
        Assert.False(settings.ContainsKey("scale"));
        Assert.False(settings.ContainsKey("overlay"));
        Assert.False((bool)settings["band_locked"]!);
        Assert.False((bool)settings["export_desktop"]!);
        Assert.Equal("name", (string)settings["sort_key"]!);
        Assert.True((bool)settings["band_hidden"]!);
        Assert.True(JsonNode.DeepEquals(original["furniture"], result["furniture"]));
        Assert.True(JsonNode.DeepEquals(original["economy"], result["economy"]));
        Assert.True(JsonNode.DeepEquals(original["roster"], result["roster"]));
    }

    [Fact]
    public void V1_WithoutSettingsObject_Migrates()
    {
        Write(_paths.SavePath, OldSave(1, null));

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Ok, result.Status);
        Assert.Equal("sessions_only", result.Save!.Settings.BarScope);
        Assert.Null(result.Save.Settings.BandPos);
    }

    [Fact]
    public void Load_V1_KeepsOriginalCopy()
    {
        byte[] original = Write(_paths.SavePath, OldSave(1, V1Settings));

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Ok, result.Status);
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(_paths.AppDataDir, "save.v1.bak.json")));
        Assert.False(File.Exists(Path.Combine(_paths.AppDataDir, "save.v2.bak.json")));
    }

    [Fact]
    public void CorruptSave_WithV1Backup_Restores_AndKeepsBackupBytes()
    {
        File.WriteAllText(_paths.SavePath, "{ broken");
        byte[] bak = Write(SaveStore.BakPathOf(_paths.SavePath), OldSave(1, V1Settings));

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Restored, result.Status);
        Assert.Equal(4, result.Save!.SaveVersion);
        Assert.Equal(1234, (long)JsonNode.Parse(File.ReadAllBytes(_paths.SavePath))!["economy"]!["balance"]!);
        Assert.Equal(bak, File.ReadAllBytes(SaveStore.BakPathOf(_paths.SavePath)));
    }

    [Theory]
    [InlineData("{ \"screen_name\": \"D1\", \"x\": 1, \"y\": 2 }")]
    [InlineData("{ \"screen_name\": \"D1\", \"bottom\": \"low\" }")]
    [InlineData("{ \"bottom\": 800 }")]
    public void V3_UnusableBandPos_LoadsAsNull_TA14_12(string bandPos)
    {
        Write(_paths.SavePath, OldSave(3, "{ \"band_pos\": " + bandPos + " }"));

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Ok, result.Status);
        Assert.Null(result.Save!.Settings.BandPos);
    }

    [Fact]
    public void V3_SessionName_ReadsAsTitle()
    {
        Write(_paths.SavePath, OldSave(3, "{ \"label_source\": \"session_name\" }"));

        Assert.Equal("title", NewStore().Load(_paths).Save!.Settings.LabelSource);
    }

    [Fact]
    public void Roundtrip_V3Settings_TA14_9()
    {
        SaveStore store = NewStore();
        store.Load(_paths);
        var model = new SaveModel { FirstRunMs = 5 };
        model.Settings.BandPos = new BandPosition("D1", 800);
        model.Settings.BandStowed = true;
        model.Settings.BandLocked = true;
        model.Settings.ExportDesktop = true;
        model.Settings.Sound = false;
        model.Settings.BarScope = "everyone";
        model.Settings.LabelSource = "folder";
        model.Settings.Tooltip = false;
        model.Settings.HintsShown.Add("onboarding_idle_card");
        model.Tucked.Chars.Add("hatsune_miku");
        model.Tucked.NullSids.Add("sid-1");
        model.OnLeave.Add("kagamine_rin");
        Assert.True(store.Save(model));

        SaveModel loaded = NewStore().Load(_paths).Save!;

        Assert.Equal(new BandPosition("D1", 800), loaded.Settings.BandPos);
        Assert.True(loaded.Settings.BandStowed);
        Assert.True(loaded.Settings.BandLocked);
        Assert.True(loaded.Settings.ExportDesktop);
        Assert.False(loaded.Settings.Sound);
        Assert.Equal("everyone", loaded.Settings.BarScope);
        Assert.Equal("folder", loaded.Settings.LabelSource);
        Assert.False(loaded.Settings.Tooltip);
        Assert.Equal(new[] { "onboarding_idle_card" }, loaded.Settings.HintsShown);
        Assert.Equal(new[] { "hatsune_miku" }, loaded.Tucked.Chars);
        Assert.Equal(new[] { "sid-1" }, loaded.Tucked.NullSids);
        Assert.Equal(new[] { "kagamine_rin" }, loaded.OnLeave);
    }
}
