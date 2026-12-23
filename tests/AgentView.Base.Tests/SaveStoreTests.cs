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

/// <summary>F14 start order (TA14-1), unknown field preservation (TA4-2).</summary>
public sealed class SaveStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FakeClock _clock = new(TestSupport.FixedWallMs);
    private readonly Paths _paths;

    public SaveStoreTests()
    {
        _paths = TestSupport.PathsIn(_temp);
        Directory.CreateDirectory(_paths.AppDataDir);
    }

    public void Dispose() => _temp.Dispose();

    private string SavePath => _paths.SavePath;

    private string BakPath => SaveStore.BakPathOf(_paths.SavePath);

    private SaveStore NewStore() => new(_clock, new FileMover(), retryMs: 0);

    private static SaveModel SampleModel()
    {
        var model = new SaveModel { FirstRunMs = TestSupport.FixedWallMs, Onboarded = true };
        model.Roster.Add(new SaveRosterMember { CharId = "hatsune_miku", JoinSeq = 1, JoinedAt = TestSupport.FixedWallMs, SkinId = "default" });
        model.Characters["hatsune_miku"] = new SaveCharacterState { Mood = 50, Affection = 0, Xp = 1.5 };
        model.Ingest.EventCursor = new EventCursor("events-2026-11-09.jsonl", 120, null, null);
        model.Ingest.SeenIds["msg_1"] = new SeenIdEntry(300, TestSupport.FixedWallMs);
        model.Ingest.TranscriptCursors["sid-1"] = new FileCursor(10, 20, 30);
        return model;
    }

    private byte[] WriteValidSave(string path, Action<JsonObject>? edit = null)
    {
        // Produce the fixture through a separate store and folder so the files under test are not touched.
        using var scratchDir = new TempDirectory();
        Paths scratch = TestSupport.PathsIn(scratchDir);
        var bootstrap = new SaveStore(_clock, new FileMover(), retryMs: 0);
        bootstrap.Load(scratch);
        Assert.True(bootstrap.Save(SampleModel()));
        JsonObject tree = JsonNode.Parse(File.ReadAllBytes(scratch.SavePath))!.AsObject();
        File.Delete(scratch.SavePath);
        edit?.Invoke(tree);
        byte[] bytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(JsonTextFormatter.Format(tree, "  ", "\n", false)) + "\n");
        File.WriteAllBytes(path, bytes);
        return bytes;
    }

    private string[] CorruptFiles() => Directory.GetFiles(_paths.AppDataDir)
        .Select(Path.GetFileName).Where(n => n!.Contains(".corrupt-", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal).ToArray()!;

    [Fact]
    public void ValidSave_LoadsAndRefreshesBak_TA14_1()
    {
        byte[] original = WriteValidSave(SavePath);
        File.WriteAllText(BakPath, "stale");

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Ok, result.Status);
        Assert.Null(result.NoticeKey);
        Assert.NotNull(result.Save);
        Assert.Equal("hatsune_miku", result.Save!.Roster.Single().CharId);
        Assert.Equal(new EventCursor("events-2026-11-09.jsonl", 120, null, null), result.Save.Ingest.EventCursor);
        Assert.Equal(new SeenIdEntry(300, TestSupport.FixedWallMs), result.Save.Ingest.SeenIds["msg_1"]);
        Assert.Equal(original, File.ReadAllBytes(BakPath));
        Assert.Empty(CorruptFiles());
    }

    [Fact]
    public void BrokenSave_ValidBak_RestoresAndKeepsOneCorruptCopy_TA14_1()
    {
        byte[] bak = WriteValidSave(BakPath);
        File.WriteAllText(SavePath, "{ broken");

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Restored, result.Status);
        Assert.Equal(SaveStore.NoticeRestored, result.NoticeKey);
        Assert.NotNull(result.Save);
        Assert.Equal(bak, File.ReadAllBytes(SavePath));
        Assert.Equal(bak, File.ReadAllBytes(BakPath));
        Assert.Equal(new[] { "save.corrupt-20261109-123456.json" }, CorruptFiles());
        Assert.Equal("{ broken", File.ReadAllText(Path.Combine(_paths.AppDataDir, "save.corrupt-20261109-123456.json")));
    }

    // cwd_key is optional in the schema: a link without it must not turn into a null that the next start rejects (F14).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SessionLinkWithoutCwdKey_SurvivesSaveAndReload(bool writtenAsNull)
    {
        WriteValidSave(SavePath, tree =>
        {
            var link = new JsonObject { ["char_id"] = "hatsune_miku", ["assign_seq"] = 1 };
            if (writtenAsNull)
            {
                link["cwd_key"] = null;
            }

            tree["session_links"] = new JsonObject { ["sid-1"] = link };
        });

        SaveStore store = NewStore();
        LoadResult first = store.Load(_paths);
        Assert.Equal(LoadStatus.Ok, first.Status);
        Assert.Equal(string.Empty, first.Save!.SessionLinks["sid-1"].CwdKey);
        Assert.True(store.Save(first.Save));

        Assert.Equal(LoadStatus.Ok, NewStore().Load(_paths).Status);
        Assert.Empty(CorruptFiles());
    }

    [Fact]
    public void SchemaInvalidSave_ValidBak_Restores()
    {
        WriteValidSave(BakPath);
        WriteValidSave(SavePath, tree => tree["economy"]!["balance"] = "lots");

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Restored, result.Status);
        Assert.Single(CorruptFiles());
    }

    [Fact]
    public void BothBroken_FreshStartWithTwoCorruptCopies_TA14_1()
    {
        File.WriteAllText(SavePath, "not json");
        File.WriteAllText(BakPath, "[1,2]");

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Fresh, result.Status);
        Assert.Equal(SaveStore.NoticeCorruptFresh, result.NoticeKey);
        Assert.Null(result.Save);
        Assert.Equal(2, CorruptFiles().Length);
        Assert.False(File.Exists(SavePath));
        Assert.False(File.Exists(BakPath));
    }

    [Fact]
    public void Version99_TooNew_FilesUntouched_AndSaveRefused_TA14_1()
    {
        byte[] save = WriteValidSave(SavePath, tree => tree["save_version"] = 99);
        byte[] bak = WriteValidSave(BakPath);

        SaveStore store = NewStore();
        LoadResult result = store.Load(_paths);

        Assert.Equal(LoadStatus.TooNew, result.Status);
        Assert.Equal(SaveStore.NoticeTooNew, result.NoticeKey);
        Assert.Null(result.Save);
        Assert.Equal(save, File.ReadAllBytes(SavePath));
        Assert.Equal(bak, File.ReadAllBytes(BakPath));
        Assert.False(store.Save(SampleModel()));
        Assert.Equal(save, File.ReadAllBytes(SavePath));
    }

    [Fact]
    public void Version0_IsMigrated_AndOriginalKept_TA14_1()
    {
        byte[] original = WriteValidSave(SavePath, tree =>
        {
            tree["save_version"] = 0;
            tree["ingest"]!.AsObject().Remove("last_ingest_ms");
        });

        LoadResult result = NewStore().Load(_paths);

        Assert.Equal(LoadStatus.Ok, result.Status);
        string versionBak = Path.Combine(_paths.AppDataDir, "save.v0.bak.json");
        Assert.True(File.Exists(versionBak));
        Assert.Equal(original, File.ReadAllBytes(versionBak));
        Assert.Equal(4, result.Save!.SaveVersion);
        Assert.Equal(TestSupport.FixedWallMs, result.Save.Ingest.LastIngestMs);
        JsonNode written = JsonNode.Parse(File.ReadAllBytes(SavePath))!;
        Assert.Equal(4, (int)written["save_version"]!);
        Assert.Equal(File.ReadAllBytes(SavePath), File.ReadAllBytes(BakPath));
    }

    [Fact]
    public void NoFiles_FreshWithoutNotice()
    {
        LoadResult result = NewStore().Load(_paths);
        Assert.Equal(new LoadResult(null, LoadStatus.Fresh, null), result);
        Assert.Empty(Directory.GetFiles(_paths.AppDataDir));
    }

    [Fact]
    public void UnknownFieldsOrphansAndNumberText_RoundTripByteIdentical_TA4_2()
    {
        byte[] original = WriteValidSave(SavePath, tree =>
        {
            tree["future_feature"] = new JsonObject { ["enabled"] = true, ["note"] = "미래 기능" };
            tree["roster"]!.AsArray().Add(new JsonObject
            {
                ["char_id"] = "kiritan_legacy", ["join_seq"] = 2, ["joined_at"] = 5, ["skin_id"] = "default",
                ["display_name"] = null, ["legacy_flag"] = 7,
            });
            tree["characters"]!["hatsune_miku"]!["xp"] = JsonNode.Parse("1.50");
            tree["economy"]!["bonus"] = JsonNode.Parse("1e3");
        });

        SaveStore store = NewStore();
        LoadResult result = store.Load(_paths);
        Assert.Equal(LoadStatus.Ok, result.Status);
        Assert.True(store.Save(result.Save!));

        Assert.Equal(original, File.ReadAllBytes(SavePath));
    }

    [Fact]
    public void Save_UpdatesKnownFieldsInPlace_KeepsUnknownOnes()
    {
        WriteValidSave(SavePath, tree => tree["zz_unknown"] = "keep");
        SaveStore store = NewStore();
        SaveModel model = store.Load(_paths).Save!;

        model.Economy.Balance = long.MaxValue;
        model.Characters.Remove("hatsune_miku");
        model.Ingest.EventCursor = new EventCursor(null, 0, "2026-11-09", new System.Collections.Generic.Dictionary<string, long> { ["1-2.jsonl"] = 9 });
        Assert.True(store.Save(model));

        JsonObject tree = JsonNode.Parse(File.ReadAllBytes(SavePath))!.AsObject();
        Assert.Equal("keep", (string)tree["zz_unknown"]!);
        Assert.Equal(long.MaxValue, (long)tree["economy"]!["balance"]!);
        Assert.Empty(tree["characters"]!.AsObject());
        Assert.Equal("{\"date\":\"2026-11-09\",\"offsets\":{\"1-2.jsonl\":9}}", tree["ingest"]!["event_cursor"]!.ToJsonString());
        Assert.Equal("zz_unknown", tree.Last().Key);
    }

    [Fact]
    public void Save_WrittenFile_HasNoTranscriptPathsAndUsesTwoSpaceLf()
    {
        SaveStore store = NewStore();
        store.Load(_paths);
        Assert.True(store.Save(SampleModel()));
        string text = File.ReadAllText(SavePath, Encoding.UTF8);
        Assert.StartsWith("{\n  \"save_version\": 4,\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        Assert.EndsWith("}\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyEventCursor_IsSavedAsNull_AndReloadsOk_F14_1()
    {
        // SeekEnd on an empty events folder returns this cursor (no file, no date).
        SaveStore store = NewStore();
        store.Load(_paths);
        SaveModel model = SampleModel();
        model.Ingest.EventCursor = new EventCursor(null, 0, null, null);
        Assert.True(store.Save(model));

        string text = File.ReadAllText(SavePath, Encoding.UTF8);
        Assert.Contains("\"event_cursor\": null", text, StringComparison.Ordinal);
        Assert.Empty(AgentView.Data.SchemaValidator.Validate(AgentView.Data.DataFiles.Save, JsonNode.Parse(text)!));

        LoadResult reloaded = NewStore().Load(_paths);
        Assert.Equal(LoadStatus.Ok, reloaded.Status);
        Assert.Null(reloaded.Save!.Ingest.EventCursor);
    }

    [Fact]
    public void EmptyEventCursor_ReplacingAFileCursorInTree_BecomesNull_AndFileCursorStaysObject()
    {
        WriteValidSave(SavePath);
        SaveStore store = NewStore();
        SaveModel model = store.Load(_paths).Save!;
        Assert.Equal("{\"file\":\"events-2026-11-09.jsonl\",\"offset\":120}",
            JsonNode.Parse(File.ReadAllBytes(SavePath))!["ingest"]!["event_cursor"]!.ToJsonString());

        model.Ingest.EventCursor = new EventCursor(null, 0, null, new System.Collections.Generic.Dictionary<string, long>());
        Assert.True(store.Save(model));
        Assert.Null(JsonNode.Parse(File.ReadAllBytes(SavePath))!["ingest"]!["event_cursor"]);
        Assert.Equal(LoadStatus.Ok, NewStore().Load(_paths).Status);

        model.Ingest.EventCursor = new EventCursor("events-2026-11-10.jsonl", 7, null, null);
        Assert.True(store.Save(model));
        Assert.Equal("{\"file\":\"events-2026-11-10.jsonl\",\"offset\":7}",
            JsonNode.Parse(File.ReadAllBytes(SavePath))!["ingest"]!["event_cursor"]!.ToJsonString());
    }

    [Fact]
    public void Save_BeforeLoad_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => NewStore().Save(new SaveModel()));
    }
}
