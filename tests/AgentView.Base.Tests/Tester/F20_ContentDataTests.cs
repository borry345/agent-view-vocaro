using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests.Tester;

/// <summary>
/// F20 content data plus the data-driven halves of F16 (credits, notice, onboarding lines). Complements GameDataLoaderTests and
/// DefaultDataTests: schema_version on every file, the "restart picks up a changed value" path (a second Load over the same
/// folder), the removal of a user file, user files with JSON that must not be tolerated, the peer rule, the xp_turn_cap
/// boundary, and the credits that cover all ten characters.
/// </summary>
public sealed class F20_ContentDataTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    private string OverrideDir => _temp.Combine("data");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void EveryDefaultFile_CarriesItsSchemaVersion_TA20_6()
    {
        foreach (string file in DataFiles.All)
        {
            JsonNode node = DataFiles.ReadDefaultNode(file);
            // timing, characters and hook_mapping moved to version 2 with the summary bar bundle (F20).
            int expected = file is DataFiles.Timing or DataFiles.Characters or DataFiles.HookMapping ? 2 : 1;
            Assert.Equal(expected, (int?)node["schema_version"]);
        }
    }

    [Theory]
    [InlineData(DataFiles.Mood)]
    [InlineData(DataFiles.Timing)]
    [InlineData(DataFiles.Economy)]
    [InlineData(DataFiles.Credits)]
    [InlineData(DataFiles.Strings)]
    public void UserFileWithoutSchemaVersion_IsRejected_BuiltinUsed_TA20_5_TA20_6(string file)
    {
        JsonNode node = DataFiles.ReadDefaultNode(file);
        node.AsObject().Remove("schema_version");
        WriteUser(file, node);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        DataIssue issue = Assert.Single(issues);
        Assert.Equal(file, issue.FileName);
        AssertBuiltinUsed(data);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("\"1\"")]
    [InlineData("1.5")]
    [InlineData("null")]
    public void UserFileWithInvalidSchemaVersionValue_IsRejected_BuiltinUsed_TA20_5_TA20_6(string versionJson)
    {
        JsonNode node = DataFiles.ReadDefaultNode(DataFiles.Mood);
        node["schema_version"] = JsonNode.Parse(versionJson);
        WriteUser(DataFiles.Mood, node);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        DataIssue issue = Assert.Single(issues);
        Assert.Equal(DataFiles.Mood, issue.FileName);
        Assert.Equal("/schema_version", issue.FirstErrorPath);
        AssertBuiltinUsed(data);
    }

    [Theory]
    [InlineData("{ \"schema_version\": 1, // comment\n \"initial\": 50 }")]
    [InlineData("{ \"schema_version\": 1, \"initial\": 50, }")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    public void UserFileWithCommentsTrailingCommaOrWrongRoot_IsReported_NeverApplied_TA20_5(string text)
    {
        Directory.CreateDirectory(OverrideDir);
        File.WriteAllText(Path.Combine(OverrideDir, DataFiles.Mood), text, new UTF8Encoding(false));

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Equal(DataFiles.Mood, Assert.Single(issues).FileName);
        Assert.Equal(50, data.Mood.Initial);
    }

    [Fact]
    public void ChangedUserValue_IsPickedUpByTheNextLoad_AndGoneWhenTheFileIsRemoved_TA20_4_TA20_7()
    {
        Assert.Equal(180, GameDataLoader.Load(OverrideDir).Data.Timing.OffDutyThresholdMin);

        JsonNode timing = DataFiles.ReadDefaultNode(DataFiles.Timing);
        timing["off_duty_threshold_min"] = 200;
        timing["game_day_hours"] = 8;
        WriteUser(DataFiles.Timing, timing);

        (GameData changed, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal(200, changed.Timing.OffDutyThresholdMin);
        Assert.Equal(8, changed.Timing.GameDayHours);

        File.Delete(Path.Combine(OverrideDir, DataFiles.Timing));
        TimingConfig back = GameDataLoader.Load(OverrideDir).Data.Timing;
        Assert.Equal((180, 12), (back.OffDutyThresholdMin, back.GameDayHours));
    }

    [Fact]
    public void UserOverrideIsPerFile_OtherFilesStayBuiltin_TA20_4()
    {
        JsonNode mood = DataFiles.ReadDefaultNode(DataFiles.Mood);
        mood["off_duty_bonus"] = 7;
        WriteUser(DataFiles.Mood, mood);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal(7, data.Mood.OffDutyBonus);
        Assert.Equal(50, data.Economy.SnackCost);
        Assert.Equal(180, data.Timing.OffDutyThresholdMin);
        Assert.Equal(10, data.Characters.Characters.Count);
    }

    [Fact]
    public void UserCredits_ChangedFooterAndNotice_AreWhatTheLoaderReturns_TA16_3()
    {
        JsonNode credits = DataFiles.ReadDefaultNode(DataFiles.Credits);
        credits["footer"] = "changed footer";
        credits["notice"]!["ko"] = "changed notice";
        WriteUser(DataFiles.Credits, credits);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal("changed footer", data.Credits.Footer);
        Assert.Equal("changed notice", data.Credits.Notice.Ko);
        Assert.Equal(5, data.Credits.Groups.Count);
    }

    [Fact]
    public void UserOnboardingLines_ComeFromTheStringsFile_TA16_15()
    {
        JsonNode strings = DataFiles.ReadDefaultNode(DataFiles.Strings);
        strings["strings"]!["onboarding.line1"] = "changed line 1";
        WriteUser(DataFiles.Strings, strings);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal("changed line 1", data.Strings.Strings["onboarding.line1"]);
        Assert.Equal(DataFiles.ReadDefaultNode(DataFiles.Strings)["strings"]!["onboarding.line2"]!.GetValue<string>(), data.Strings.Strings["onboarding.line2"]);
    }

    [Fact]
    public void UserStringsWithoutRequiredStateName_CrossFails_StringsReverted_NoSilentWrongValue_TA20_5()
    {
        JsonNode strings = DataFiles.ReadDefaultNode(DataFiles.Strings);
        string firstStateKey = strings["strings"]!.AsObject().Select(p => p.Key).First(k => k.StartsWith("state.", StringComparison.Ordinal));
        strings["strings"]!.AsObject().Remove(firstStateKey);
        WriteUser(DataFiles.Strings, strings);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Contains(issues, i => i.FileName == DataFiles.Strings);
        Assert.True(data.Strings.Strings.ContainsKey(firstStateKey));
    }

    [Fact]
    public void UserHookMappingWithUnknownAction_IsRejected_BuiltinMappingUsed_TA20_5()
    {
        JsonNode mapping = DataFiles.ReadDefaultNode(DataFiles.HookMapping);
        mapping["rules"]![0]!["action"] = "do_something_else";
        WriteUser(DataFiles.HookMapping, mapping);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Equal(DataFiles.HookMapping, Assert.Single(issues).FileName);
        Assert.Equal(10, data.HookMapping.Rules.Count);
        Assert.Equal("permission_open", data.HookMapping.Rules[0].Action);
    }

    [Fact]
    public void UserHookMappingValid_IsApplied_TA20_3_TA20_7()
    {
        JsonNode mapping = DataFiles.ReadDefaultNode(DataFiles.HookMapping);
        mapping["ignored_session_ids"] = new JsonArray("selftest", "other-ignored");
        WriteUser(DataFiles.HookMapping, mapping);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal(new[] { "selftest", "other-ignored" }, data.HookMapping.IgnoredSessionIds.ToArray());
    }

    [Fact]
    public void XpTurnCapExactlyOne_IsAccepted_ZeroAndNegativeAreRejected()
    {
        JsonNode one = DataFiles.ReadDefaultNode(DataFiles.Economy);
        one["xp_turn_cap"] = 1;
        WriteUser(DataFiles.Economy, one);
        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal(1, data.Economy.XpTurnCap);

        foreach (int bad in new[] { 0, -5 })
        {
            JsonNode economy = DataFiles.ReadDefaultNode(DataFiles.Economy);
            economy["xp_turn_cap"] = bad;
            WriteUser(DataFiles.Economy, economy);
            (GameData reverted, IReadOnlyList<DataIssue> badIssues) = GameDataLoader.Load(OverrideDir);
            Assert.Equal(new DataIssue(DataFiles.Economy, "/xp_turn_cap", null), Assert.Single(badIssues));
            Assert.Equal(20, reverted.Economy.XpTurnCap);
        }
    }

    [Fact]
    public void PeerRule_UserCharactersAddsCreditGroupMissingFromBuiltinCredits_BothFilesReported_BuiltinPairUsed_TA20_5()
    {
        JsonNode characters = DataFiles.ReadDefaultNode(DataFiles.Characters);
        characters["characters"]![0]!["credit_group"] = "no_such_group";
        WriteUser(DataFiles.Characters, characters);
        JsonNode credits = DataFiles.ReadDefaultNode(DataFiles.Credits);
        credits["footer"] = "user footer";
        WriteUser(DataFiles.Credits, credits);

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Contains(issues, i => i.FileName == DataFiles.Characters);
        Assert.Equal("miku", data.Characters.Characters[0].Id);
        Assert.Equal("crypton", data.Characters.Characters[0].CreditGroup);
        Assert.Equal(10, data.Characters.Characters.Count);
    }

    [Fact]
    public void Characters_EachHasOneDefaultSkinSlot_AndRoomForMore_TA20_8()
    {
        foreach (CharacterDef def in TestSupport.Defaults().Characters.Characters)
        {
            Assert.Single(def.Skins, s => s.Id == def.DefaultSkin);
            Assert.True(def.Skins.Count >= 1);
        }

        // The extension slot: a user file may list a second skin and it is applied.
        JsonNode characters = DataFiles.ReadDefaultNode(DataFiles.Characters);
        characters["characters"]![0]!["skins"]!.AsArray().Add(new JsonObject { ["id"] = "summer", ["name_key"] = "skin.default.name" });
        WriteUser(DataFiles.Characters, characters);
        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(OverrideDir);
        Assert.Empty(issues);
        Assert.Equal(new[] { "default", "summer" }, data.Characters.Characters[0].Skins.Select(s => s.Id).ToArray());
    }

    [Fact]
    public void SpecListedConstants_LiveInDataFiles_WithTheSpecDefaults_TA20_2()
    {
        GameData data = TestSupport.Defaults();
        Assert.Equal(12, data.Timing.GameDayHours);
        Assert.Equal(60, data.Timing.HummingMin);
        Assert.Equal(6, data.Interactions.Gift.BigCooldownH);
        Assert.Equal(60, data.Interactions.Cheer.CooldownSec);
        Assert.Equal(10, data.Timing.OffDutyCardMin);
        Assert.True(data.Timing.OffDutyThresholdMin > 60);
        Assert.Equal(50, data.Mood.Initial);
        Assert.Equal(0, data.Affection.Initial);
        Assert.Equal(3, data.Mood.OffDutyBonus);
        Assert.Equal("(미배정)", data.Strings.Strings[data.Characters.NullCharacter.NameKey]);
        Assert.False(string.IsNullOrEmpty(data.Characters.NullCharacter.SpriteDir));
        Assert.Equal(10, data.HookMapping.Rules.Count);
        Assert.NotEmpty(data.Poses.States);
        Assert.NotEmpty(data.Poses.Actions);
        Assert.NotEmpty(data.Ui.SortKeys);
    }

    [Fact]
    public void Credits_CoverAllTenCharactersWithTheirOwnRightsHolderLine_TA16_2()
    {
        GameData data = TestSupport.Defaults();
        var names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["miku"] = "初音ミク", ["rin"] = "鏡音リン", ["len"] = "鏡音レン", ["luka"] = "巡音ルカ", ["kaito"] = "KAITO",
            ["meiko"] = "MEIKO", ["neru"] = "亞北ネル", ["teto"] = "重音テト", ["una"] = "音街ウナ", ["adachi_rei"] = "足立レイ",
        };
        Assert.Equal(10, data.Characters.Characters.Count);
        foreach (CharacterDef def in data.Characters.Characters)
        {
            CreditGroup group = Assert.Single(data.Credits.Groups, g => g.Id == def.CreditGroup);
            Assert.Contains(def.Id, group.Characters);
            Assert.Contains(names[def.Id], group.Text, StringComparison.Ordinal);
            Assert.Contains("■", group.Text, StringComparison.Ordinal);
        }

        Assert.Equal(10, data.Credits.Groups.SelectMany(g => g.Characters).Distinct().Count());
    }

    [Fact]
    public void CreditsNotice_StatesUnofficialNonProfitFanWorkWithoutOfficialAssets_TA16_1()
    {
        CreditNotice notice = TestSupport.Defaults().Credits.Notice;
        Assert.Contains("비영리", notice.Ko, StringComparison.Ordinal);
        Assert.Contains("팬", notice.Ko, StringComparison.Ordinal);
        Assert.Contains("비공식", notice.Ko, StringComparison.Ordinal);
        Assert.Contains("공식 일러스트·로고·음성", notice.Ko, StringComparison.Ordinal);
        Assert.Contains("사용하지 않았습니다", notice.Ko, StringComparison.Ordinal);
    }

    [Fact]
    public void OnboardingHasThreeLines_AndNoModeOrDifficultyString_TA16_13_TA16_14()
    {
        IReadOnlyDictionary<string, string> strings = TestSupport.Defaults().Strings.Strings;
        foreach (string key in new[] { "onboarding.line1", "onboarding.line2", "onboarding.line3" })
        {
            Assert.False(string.IsNullOrWhiteSpace(strings[key]), key);
        }

        Assert.DoesNotContain(strings.Keys, k => k.Contains("difficulty", StringComparison.OrdinalIgnoreCase)
                                                 || k.Contains("onboarding.mode", StringComparison.OrdinalIgnoreCase));
    }

    private void WriteUser(string file, JsonNode doc)
    {
        Directory.CreateDirectory(OverrideDir);
        File.WriteAllText(Path.Combine(OverrideDir, file), doc.ToJsonString(), new UTF8Encoding(false));
    }

    private static void AssertBuiltinUsed(GameData data)
    {
        GameData builtin = TestSupport.Defaults();
        Assert.Equal((builtin.Mood.Initial, builtin.Mood.OffDutyBonus, builtin.Mood.RisePerSimHour), (data.Mood.Initial, data.Mood.OffDutyBonus, data.Mood.RisePerSimHour));
        Assert.Equal((builtin.Timing.GameDayHours, builtin.Timing.OffDutyThresholdMin, builtin.Timing.HummingMin), (data.Timing.GameDayHours, data.Timing.OffDutyThresholdMin, data.Timing.HummingMin));
        Assert.Equal((builtin.Economy.SnackCost, builtin.Economy.XpTurnCap), (data.Economy.SnackCost, data.Economy.XpTurnCap));
        Assert.Equal(builtin.Credits.Footer, data.Credits.Footer);
        Assert.Equal(builtin.Strings.Strings["onboarding.line1"], data.Strings.Strings["onboarding.line1"]);
    }
}
