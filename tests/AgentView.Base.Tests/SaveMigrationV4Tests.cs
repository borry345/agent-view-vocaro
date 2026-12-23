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

/// <summary>F14 save v4: the character ids became full names (TA14-13).</summary>
public sealed class SaveMigrationV4Tests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FakeClock _clock = new(TestSupport.FixedWallMs);
    private readonly Paths _paths;

    public SaveMigrationV4Tests()
    {
        _paths = TestSupport.PathsIn(_temp);
        Directory.CreateDirectory(_paths.AppDataDir);
    }

    public void Dispose() => _temp.Dispose();

    private const string V3Save = """
        {
          "save_version": 3, "first_run_ms": 5, "onboarded": true,
          "roster": [
            { "char_id": "miku", "join_seq": 1 },
            { "char_id": "adachi_rei", "join_seq": 2 },
            { "char_id": "mod_char", "join_seq": 3 }
          ],
          "favorites": [ { "char_id": "teto", "at_ms": 9 } ],
          "characters": {
            "rin": { "mood": 1, "affection": 2, "g_reset_sim_ms": 0, "xp": 3 },
            "kaito": { "mood": 4, "affection": 5, "g_reset_sim_ms": 0, "xp": 6 },
            "len": { "mood": 7, "affection": 8, "g_reset_sim_ms": 0, "xp": 9 }
          },
          "furniture": [
            { "iid": "f1", "def_id": "desk_basic", "placed": null, "owner_char": "luka", "is_default": true },
            { "iid": "f2", "def_id": "desk_basic", "placed": null, "owner_char": null, "is_default": true }
          ],
          "session_links": { "sid-1": { "char_id": "neru", "assign_seq": 1 } },
          "folder_regulars": { "c:/work": "una" },
          "last_big_gift_ms": { "miku": 11, "meiko": 12 },
          "streaks": { "teto": { "pet": { "window_start_ms": 1, "count": 2 } } },
          "tucked": { "chars": [ "len", "meiko" ], "null_sids": [ "miku" ] },
          "on_leave": [ "rin" ],
          "my_extra": { "miku": 1 }
        }
        """;

    private static JsonObject Migrated() => SaveMigrations.Migrate(JsonNode.Parse(V3Save)!.AsObject());

    private static string[] Keys(JsonNode node) => node.AsObject().Select(p => p.Key).ToArray();

    private static string[] Strings(JsonNode node) => node.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    [Fact]
    public void V3_To_V4_RenamesEveryCharacterId_TA14_13()
    {
        JsonObject result = Migrated();

        Assert.Equal(4, (int)result["save_version"]!);
        Assert.Equal(new[] { "hatsune_miku", "adachi_rei", "mod_char" },
                     result["roster"]!.AsArray().Select(m => (string)m!["char_id"]!).ToArray());
        Assert.Equal("kasane_teto", (string)result["favorites"]![0]!["char_id"]!);
        Assert.Equal("megurine_luka", (string)result["furniture"]![0]!["owner_char"]!);
        Assert.Null(result["furniture"]![1]!["owner_char"]);
        Assert.Equal("akita_neru", (string)result["session_links"]!["sid-1"]!["char_id"]!);
        Assert.Equal("otomachi_una", (string)result["folder_regulars"]!["c:/work"]!);
        Assert.Equal(new[] { "kagamine_len", "meiko" }, Strings(result["tucked"]!["chars"]!));
        Assert.Equal(new[] { "kagamine_rin" }, Strings(result["on_leave"]!));
    }

    [Fact]
    public void V3_To_V4_RenamesKeys_KeepsOrderAndValues_TA14_13()
    {
        JsonObject result = Migrated();

        Assert.Equal(new[] { "kagamine_rin", "kaito", "kagamine_len" }, Keys(result["characters"]!));
        Assert.Equal(3, (int)result["characters"]!["kagamine_rin"]!["xp"]!);
        Assert.Equal(9, (int)result["characters"]!["kagamine_len"]!["xp"]!);
        Assert.Equal(new[] { "hatsune_miku", "meiko" }, Keys(result["last_big_gift_ms"]!));
        Assert.Equal(11, (int)result["last_big_gift_ms"]!["hatsune_miku"]!);
        Assert.Equal(2, (int)result["streaks"]!["kasane_teto"]!["pet"]!["count"]!);
    }

    [Fact]
    public void V3_To_V4_LeavesOtherPartsAlone()
    {
        JsonObject result = Migrated();

        Assert.Equal(new[] { "miku" }, Strings(result["tucked"]!["null_sids"]!));
        Assert.Equal(1, (int)result["my_extra"]!["miku"]!);
        Assert.Equal("desk_basic", (string)result["furniture"]![0]!["def_id"]!);
    }

    [Fact]
    public void Load_V3_ReadsTheNewIds_AndKeepsOriginalCopy()
    {
        byte[] original = Encoding.UTF8.GetBytes(
            "{ \"save_version\": 3, \"first_run_ms\": 5, \"onboarded\": true, \"economy\": { \"balance\": 1, \"token_remainder\": 0 }"
            + ", \"roster\": [ { \"char_id\": \"miku\", \"join_seq\": 1 } ] }");
        File.WriteAllBytes(_paths.SavePath, original);

        LoadResult result = new SaveStore(_clock, new FileMover(), retryMs: 0).Load(_paths);

        Assert.Equal(LoadStatus.Ok, result.Status);
        Assert.Equal(4, result.Save!.SaveVersion);
        Assert.Equal("hatsune_miku", Assert.Single(result.Save.Roster).CharId);
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(_paths.AppDataDir, "save.v3.bak.json")));
    }
}
