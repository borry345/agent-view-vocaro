using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>TA20-3/TA20-5 and the M18 keyword observations for JsonSchema.Net 8.0.5.</summary>
public sealed class SchemaValidatorTests
{
    public static IEnumerable<object[]> AllDataFiles() => DataFiles.All.Select(f => new object[] { f });

    private static JsonNode Default(string file) => DataFiles.ReadDefaultNode(file);

    private static DataIssue Single(string file, JsonNode doc)
    {
        IReadOnlyList<DataIssue> issues = SchemaValidator.Validate(file, doc);
        return Assert.Single(issues);
    }

    [Theory]
    [MemberData(nameof(AllDataFiles))]
    public void BuiltinFile_PassesSchema_TA20_3(string file)
    {
        Assert.Empty(SchemaValidator.Validate(file, Default(file)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10_000_000)]
    public void Economy_TokensPerUnitBoundaries_Pass_TA20_5(long value)
    {
        JsonNode doc = Default(DataFiles.Economy);
        doc["conversion"]!["tokens_per_unit"] = value;
        Assert.Empty(SchemaValidator.Validate(DataFiles.Economy, doc));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10_000_001)]
    public void Economy_TokensPerUnitOutOfRange_Fails_TA20_5(long value)
    {
        JsonNode doc = Default(DataFiles.Economy);
        doc["conversion"]!["tokens_per_unit"] = value;
        DataIssue issue = Single(DataFiles.Economy, doc);
        Assert.Equal(DataFiles.Economy, issue.FileName);
        Assert.Equal("/conversion/tokens_per_unit", issue.FirstErrorPath);
        Assert.Null(issue.PeerFileName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void Economy_WeightBoundaries_Pass_TA20_5(int value)
    {
        JsonNode doc = Default(DataFiles.Economy);
        doc["conversion"]!["weights"]!["output_tokens"] = value;
        Assert.Empty(SchemaValidator.Validate(DataFiles.Economy, doc));
    }

    [Theory]
    [InlineData(1001)]
    [InlineData(-1)]
    public void Economy_WeightOutOfRange_Fails_TA20_5(int value)
    {
        JsonNode doc = Default(DataFiles.Economy);
        doc["conversion"]!["weights"]!["output_tokens"] = value;
        Assert.Equal("/conversion/weights/output_tokens", Single(DataFiles.Economy, doc).FirstErrorPath);
    }

    [Fact]
    public void Economy_WeightNotInteger_Fails_KeywordType()
    {
        JsonNode doc = Default(DataFiles.Economy);
        doc["conversion"]!["weights"]!["input_tokens"] = 1.5;
        Assert.Equal("/conversion/weights/input_tokens", Single(DataFiles.Economy, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_Required()
    {
        JsonObject doc = Default(DataFiles.Mood).AsObject();
        doc.Remove("schema_version");
        Assert.Equal("/", Single(DataFiles.Mood, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_Type()
    {
        JsonNode doc = Default(DataFiles.Mood);
        doc["initial"] = "50";
        Assert.Equal("/initial", Single(DataFiles.Mood, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_AdditionalProperties()
    {
        JsonNode doc = Default(DataFiles.Economy);
        doc["conversion"]!["weights"]!["extra_tokens"] = 1;
        Assert.Equal("/conversion/weights/extra_tokens", Single(DataFiles.Economy, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_Enum()
    {
        JsonNode doc = Default(DataFiles.Furniture);
        doc["furniture"]![0]!["slot"] = "ceiling";
        Assert.Equal("/furniture/0/slot", Single(DataFiles.Furniture, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_EnumWithNull_AcceptsNull()
    {
        JsonNode doc = Default(DataFiles.Dialogue);
        doc["sets"]!["default"]![0]!["mood_band"] = null;
        Assert.Empty(SchemaValidator.Validate(DataFiles.Dialogue, doc));
        doc["sets"]!["default"]![0]!["mood_band"] = "great";
        Assert.Equal("/sets/default/0/mood_band", Single(DataFiles.Dialogue, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_PrefixItems_ChecksPositionalTypes()
    {
        JsonNode doc = Default(DataFiles.Chatter);
        doc["interval_sec"] = new JsonArray("120", 360);
        Assert.Equal("/interval_sec/0", Single(DataFiles.Chatter, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_ItemsFalse_AfterPrefixItems_RejectsExtraElements()
    {
        JsonNode doc = Default(DataFiles.Chatter);
        doc["interval_sec"] = new JsonArray(120, 360, 400);
        Assert.StartsWith("/interval_sec/", Single(DataFiles.Chatter, doc).FirstErrorPath);

        doc["interval_sec"] = new JsonArray(120, 360);
        Assert.Empty(SchemaValidator.Validate(DataFiles.Chatter, doc));
    }

    [Fact]
    public void Observed_ItemsAfterPrefixItems_ReportsIndexRelativeToPrefix_M18()
    {
        // M18 observation for JsonSchema.Net 8.0.5: validation is correct, but the error for the first element covered by
        // "items" (absolute index 2) is reported at index 0, i.e. relative to the end of prefixItems. This test pins the
        // observed behaviour so a library change is noticed; it is not a requirement of ours.
        JsonNode doc = Default(DataFiles.Chatter);
        doc["interval_sec"] = new JsonArray(120, 360, 400);
        Assert.Equal("/interval_sec/0", Single(DataFiles.Chatter, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_MinItems()
    {
        JsonNode doc = Default(DataFiles.Chatter);
        doc["interval_sec"] = new JsonArray(120);
        Assert.Equal("/interval_sec", Single(DataFiles.Chatter, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_RefIntoDefs_IsResolved()
    {
        // characters[] items are only reachable through "$ref": "#/$defs/character".
        JsonNode doc = Default(DataFiles.Characters);
        doc["characters"]![0]!["skins"] = new JsonArray();
        Assert.Equal("/characters/0/skins", Single(DataFiles.Characters, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_Pattern()
    {
        JsonNode doc = Default(DataFiles.Characters);
        doc["characters"]![0]!["id"] = "Miku-1";
        Assert.Equal("/characters/0/id", Single(DataFiles.Characters, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_UnevaluatedProperties()
    {
        JsonNode doc = Default(DataFiles.Ui);
        doc["bubble"]!["sleeping"] = "z";
        Assert.Equal("/bubble/sleeping", Single(DataFiles.Ui, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_TypeArrayWithNull()
    {
        JsonNode doc = Default(DataFiles.Dorm);
        Assert.Null(doc["grades"]![0]!["upgrade_cost"]);
        doc["grades"]![0]!["upgrade_cost"] = "free";
        Assert.Equal("/grades/0/upgrade_cost", Single(DataFiles.Dorm, doc).FirstErrorPath);
    }

    [Fact]
    public void Keyword_AnyOf_SaveEventCursorShapes()
    {
        JsonObject save = MinimalSave();
        save["ingest"] = new JsonObject { ["event_cursor"] = new JsonObject { ["file"] = "events-2026-11-09.jsonl", ["offset"] = 10 } };
        Assert.Empty(SchemaValidator.Validate(DataFiles.Save, save));

        save["ingest"] = new JsonObject
        {
            ["event_cursor"] = new JsonObject { ["date"] = "2026-11-09", ["offsets"] = new JsonObject { ["1-2.jsonl"] = 5 } },
        };
        Assert.Empty(SchemaValidator.Validate(DataFiles.Save, save));

        save["ingest"] = new JsonObject { ["event_cursor"] = new JsonObject { ["file"] = "events-2026-11-09.jsonl" } };
        Assert.Equal("/ingest/event_cursor", Single(DataFiles.Save, save).FirstErrorPath);
    }

    [Fact]
    public void Save_UnknownKeysAreAllowed()
    {
        JsonObject save = MinimalSave();
        save["future_feature"] = new JsonObject { ["x"] = 1 };
        save["economy"]!["bonus_pool"] = 3;
        Assert.Empty(SchemaValidator.Validate(DataFiles.Save, save));
    }

    [Fact]
    public void FirstErrorPath_Example_IsJsonPointer()
    {
        JsonNode doc = Default(DataFiles.Timing);
        doc["poll"]!["events_sec"] = 0;
        DataIssue issue = Single(DataFiles.Timing, doc);
        Assert.Equal(new DataIssue("timing.json", "/poll/events_sec", null), issue);
    }

    internal static JsonObject MinimalSave() => new()
    {
        ["save_version"] = 1,
        ["first_run_ms"] = TestSupport.FixedWallMs,
        ["economy"] = new JsonObject { ["balance"] = 0, ["token_remainder"] = 0 },
        ["roster"] = new JsonArray(),
    };
}
