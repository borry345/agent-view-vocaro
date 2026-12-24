using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>F20 loader behaviour: user override per file, schema/cross failure falls back to the default (TA20-1/2/3/4/5).</summary>
public sealed class GameDataLoaderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    private string OverrideDir => _temp.Combine("data");

    public void Dispose() => _temp.Dispose();

    private void WriteUser(string file, JsonNode doc)
    {
        Directory.CreateDirectory(OverrideDir);
        File.WriteAllText(Path.Combine(OverrideDir, file), doc.ToJsonString(), new UTF8Encoding(false));
    }

    private (GameData Data, IReadOnlyList<DataIssue> Issues) Load() => GameDataLoader.Load(OverrideDir);

    [Fact]
    public void Builtin_LoadsWithoutIssues_TA20_3()
    {
        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Empty(issues);
        Assert.Equal(10, data.Characters.Characters.Count);
        Assert.Equal(10_000, data.Economy.Conversion.TokensPerUnit);
        Assert.Equal(180, data.Timing.OffDutyThresholdMin);
    }

    [Fact]
    public void UserMoodFailsSchema_BuiltinUsed_OneIssue_TA20_1()
    {
        JsonNode mood = DataFiles.ReadDefaultNode(DataFiles.Mood);
        mood["initial"] = 70;
        mood["rise_per_sim_hour"] = "fast";
        WriteUser(DataFiles.Mood, mood);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        DataIssue issue = Assert.Single(issues);
        Assert.Equal(DataFiles.Mood, issue.FileName);
        Assert.Equal("/rise_per_sim_hour", issue.FirstErrorPath);
        Assert.Equal(50, data.Mood.Initial);
    }

    [Fact]
    public void UserTimingHumming240_CrossFails_TimingReverted_TA20_2()
    {
        JsonNode timing = DataFiles.ReadDefaultNode(DataFiles.Timing);
        timing["humming_min"] = 240;
        WriteUser(DataFiles.Timing, timing);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Timing, "/humming_min", null), Assert.Single(issues));
        Assert.Equal(60, data.Timing.HummingMin);
    }

    [Fact]
    public void UserEmotes_ReplaceTheGlyphs_AndAreDroppedWhenAUsedNameIsMissing_F20()
    {
        JsonNode emotes = DataFiles.ReadDefaultNode(DataFiles.Emotes);
        emotes["emotes"]!["smile"] = "\u263A";
        WriteUser(DataFiles.Emotes, emotes);
        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Empty(issues);
        Assert.Equal("\u263A", data.Emotes.Emotes["smile"]);

        emotes["emotes"]!.AsObject().Remove("tired");
        WriteUser(DataFiles.Emotes, emotes);
        (data, issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Emotes, "/sets/default/0/icons/0", DataFiles.Dialogue), Assert.Single(issues));
        Assert.Equal("\U0001F642", data.Emotes.Emotes["smile"]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void UserTimingDetectionPollOutOfRange_Reverted_TA17_2(int seconds)
    {
        JsonNode timing = DataFiles.ReadDefaultNode(DataFiles.Timing);
        timing["poll"]!["transcripts_sec"] = seconds;
        WriteUser(DataFiles.Timing, timing);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(DataFiles.Timing, Assert.Single(issues).FileName);
        Assert.Equal(3, data.Timing.Poll.TranscriptsSec);
    }

    [Fact]
    public void UserEconomyTokensPerUnitZero_BuiltinUsed_TA20_5()
    {
        JsonNode economy = DataFiles.ReadDefaultNode(DataFiles.Economy);
        economy["conversion"]!["tokens_per_unit"] = 0;
        WriteUser(DataFiles.Economy, economy);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Economy, "/conversion/tokens_per_unit", null), Assert.Single(issues));
        Assert.Equal(10_000, data.Economy.Conversion.TokensPerUnit);
    }

    [Fact]
    public void UserEconomyWeight1001_BuiltinUsed_TA20_5()
    {
        JsonNode economy = DataFiles.ReadDefaultNode(DataFiles.Economy);
        economy["conversion"]!["weights"]!["output_tokens"] = 1001;
        WriteUser(DataFiles.Economy, economy);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(DataFiles.Economy, Assert.Single(issues).FileName);
        Assert.Equal(1, data.Economy.Conversion.Weights.OutputTokens);
    }

    [Fact]
    public void UserEconomyBoundaryValues_AreApplied_TA20_5()
    {
        JsonNode economy = DataFiles.ReadDefaultNode(DataFiles.Economy);
        economy["conversion"]!["tokens_per_unit"] = 10_000_000;
        economy["conversion"]!["weights"]!["output_tokens"] = 1000;
        economy["conversion"]!["weights"]!["input_tokens"] = 0;
        WriteUser(DataFiles.Economy, economy);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Empty(issues);
        Assert.Equal(10_000_000, data.Economy.Conversion.TokensPerUnit);
        Assert.Equal(1000, data.Economy.Conversion.Weights.OutputTokens);
        Assert.Equal(0, data.Economy.Conversion.Weights.InputTokens);
    }

    [Fact]
    public void UserEconomyWithoutXpTurnCap_DefaultsTo20()
    {
        JsonNode economy = DataFiles.ReadDefaultNode(DataFiles.Economy);
        economy["snack_cost"] = 70;
        economy.AsObject().Remove("xp_turn_cap");
        WriteUser(DataFiles.Economy, economy);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Empty(issues);
        Assert.Equal(70, data.Economy.SnackCost);
        Assert.Equal(20, data.Economy.XpTurnCap);
    }

    [Fact]
    public void UserEconomyXpTurnCapBelowOne_BuiltinUsed()
    {
        JsonNode economy = DataFiles.ReadDefaultNode(DataFiles.Economy);
        economy["xp_turn_cap"] = 0.5;
        WriteUser(DataFiles.Economy, economy);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Economy, "/xp_turn_cap", null), Assert.Single(issues));
        Assert.Equal(20, data.Economy.XpTurnCap);
    }

    [Fact]
    public void UserCharactersWithNine_PoolShrinks_TA20_4()
    {
        JsonNode characters = DataFiles.ReadDefaultNode(DataFiles.Characters);
        characters["characters"]!.AsArray().RemoveAt(9);
        WriteUser(DataFiles.Characters, characters);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Empty(issues);
        Assert.Equal(9, data.Characters.Characters.Count);
    }

    [Fact]
    public void UserCreditsMissingGroup_CreditsReverted_WithPeer()
    {
        JsonNode credits = DataFiles.ReadDefaultNode(DataFiles.Credits);
        credits["groups"]!.AsArray().RemoveAt(4);
        WriteUser(DataFiles.Credits, credits);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Credits, "/characters/9/credit_group", DataFiles.Characters), Assert.Single(issues));
        Assert.Equal(5, data.Credits.Groups.Count);
    }

    [Fact]
    public void UserItemsWithBasicRow_Reverted()
    {
        JsonNode items = DataFiles.ReadDefaultNode(DataFiles.Items);
        items["items"]!.AsArray().Add(new JsonObject { ["id"] = "_basic", ["name_key"] = "item.negi.name", ["price"] = 1, ["sprite"] = "x.png" });
        WriteUser(DataFiles.Items, items);

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Items, "/items/3/id", null), Assert.Single(issues));
        Assert.Equal(3, data.Items.Items.Count);
    }

    [Fact]
    public void UserFileNotJson_Reported()
    {
        Directory.CreateDirectory(OverrideDir);
        File.WriteAllText(Path.Combine(OverrideDir, DataFiles.Ui), "{ // comment\n }");

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(new DataIssue(DataFiles.Ui, "/", null), Assert.Single(issues));
        Assert.Equal(3, data.Ui.DefaultScale);
    }

    [Fact]
    public void ValidUserFileWithBom_ReplacesDefaultWholesale()
    {
        JsonNode ui = DataFiles.ReadDefaultNode(DataFiles.Ui);
        ui["default_scale"] = 2;
        Directory.CreateDirectory(OverrideDir);
        File.WriteAllText(Path.Combine(OverrideDir, DataFiles.Ui), ui.ToJsonString(), new UTF8Encoding(true));

        (GameData data, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Empty(issues);
        Assert.Equal(2, data.Ui.DefaultScale);
    }

    [Fact]
    public void SeveralBadUserFiles_EachReportedOnce()
    {
        JsonNode timing = DataFiles.ReadDefaultNode(DataFiles.Timing);
        timing["humming_min"] = 240;
        WriteUser(DataFiles.Timing, timing);
        JsonNode mood = DataFiles.ReadDefaultNode(DataFiles.Mood);
        mood["initial"] = "x";
        WriteUser(DataFiles.Mood, mood);

        (_, IReadOnlyList<DataIssue> issues) = Load();
        Assert.Equal(2, issues.Count);
        Assert.Contains(issues, i => i.FileName == DataFiles.Mood);
        Assert.Contains(issues, i => i.FileName == DataFiles.Timing);
    }
}
