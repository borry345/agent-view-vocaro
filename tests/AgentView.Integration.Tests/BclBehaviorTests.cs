using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Ingest;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>
/// M19 (TECH 6.2): System.Text.Json and BCL behaviour the design relies on, recorded as assertions on this SDK (.NET 8).
/// Items 1-4 and 6; item 5 (TickCount64 across sleep) needs a real suspend and stays a manual measurement.
/// </summary>
public sealed class BclBehaviorTests
{
    // M19-1 (R2): same-level duplicate keys. JsonDocument keeps both and TryGetProperty returns the last one; JsonNode.Parse
    // only fails when the object is first accessed (so an installer reading settings.json through JsonObject stops there, TA16-7).
    [Fact]
    public void M19_1_DuplicateKeys_JsonDocumentLastWins_JsonObjectThrowsOnAccess()
    {
        const string Duplicated = "{\"input_tokens\":1,\"input_tokens\":2}";
        using JsonDocument doc = JsonDocument.Parse(Duplicated);
        Assert.True(doc.RootElement.TryGetProperty("input_tokens", out JsonElement value));
        Assert.Equal(2, value.GetInt32());
        Assert.Equal(2, doc.RootElement.EnumerateObject().Count());

        JsonNode node = JsonNode.Parse(Duplicated)!;
        Assert.Throws<ArgumentException>(() => node.AsObject().Count);
    }

    // M19-2: .NET 8 has no indent width option on the serializer or the writer, so JsonTextFormatter stays the formatter.
    [Fact]
    public void M19_2_NoIndentWidthOption_OnSerializerOrWriterOptions()
    {
        Assert.Null(typeof(JsonSerializerOptions).GetProperty("IndentSize"));
        Assert.Null(typeof(JsonSerializerOptions).GetProperty("IndentCharacter"));
        Assert.Null(typeof(JsonWriterOptions).GetProperty("IndentSize"));
        Assert.Null(typeof(JsonWriterOptions).GetProperty("IndentCharacter"));
    }

    // M19-3 (TA16-6): numbers parsed into JsonNode are written back with their original text.
    [Fact]
    public void M19_3_JsonNodeRoundTrip_KeepsNumberText()
    {
        const string Numbers = "{\"a\":1.0,\"b\":1e3,\"c\":18446744073709551616,\"d\":-0.50}";
        Assert.Equal(Numbers, JsonNode.Parse(Numbers)!.ToJsonString());

        // Moving a parsed value into another tree keeps the text too (the installer rebuilds hook groups this way).
        JsonObject source = JsonNode.Parse(Numbers)!.AsObject();
        JsonNode moved = source["b"]!;
        source.Remove("b");
        var target = new JsonObject { ["b"] = moved };
        Assert.Equal("{\"b\":1e3}", target.ToJsonString());
    }

    // M19-4: JsonNamingPolicy.SnakeCaseLower exists in .NET 8 and maps the save key names.
    [Fact]
    public void M19_4_SnakeCaseLower_Exists_AndMapsSaveKeys()
    {
        JsonNamingPolicy policy = JsonNamingPolicy.SnakeCaseLower;
        Assert.Equal("last_ingest_ms", policy.ConvertName("LastIngestMs"));
        Assert.Equal("first_run_ms", policy.ConvertName("FirstRunMs"));
        Assert.Equal("save_version", policy.ConvertName("SaveVersion"));
        var options = new JsonSerializerOptions { PropertyNamingPolicy = policy };
        Assert.Equal("{\"last_ingest_ms\":5}", JsonSerializer.Serialize(new Probe(5), options));
    }

    // M19-6 (R4): the file mtime seen by File.GetLastWriteTimeUtc and FileProbe.Stat moves as soon as an append is closed,
    // and also while the writer still holds the handle after Flush. The start mtime is set far in the past so the check does
    // not depend on clock resolution.
    [Fact]
    public void M19_6_AppendMovesMtime_AfterCloseAndWhileOpenAfterFlush()
    {
        using var temp = new TempDirectory();
        string path = temp.Combine("events-2000-01-01.jsonl");
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes("{}\n"));
        var old = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var probe = new FileProbe();

        File.SetLastWriteTimeUtc(path, old);
        long oldNs = probe.Stat(path)!.MtimeNs;
        using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            stream.Write(Encoding.UTF8.GetBytes("{}\n"));
        }

        Assert.True(File.GetLastWriteTimeUtc(path) > old);
        Assert.True(probe.Stat(path)!.MtimeNs > oldNs);
        Assert.Equal(6, probe.Stat(path)!.Length);

        File.SetLastWriteTimeUtc(path, old);
        using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            stream.Write(Encoding.UTF8.GetBytes("{}\n"));
            stream.Flush(flushToDisk: false);
            Assert.True(File.GetLastWriteTimeUtc(path) > old);
            Assert.True(probe.Stat(path)!.MtimeNs > oldNs);
            Assert.Equal(9, probe.Stat(path)!.Length);
        }
    }

    private sealed record Probe(long LastIngestMs);
}
