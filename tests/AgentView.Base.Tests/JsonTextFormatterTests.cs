using System.Text;
using System.Text.Json.Nodes;
using AgentView.Save;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>Round trip of the shared formatter (TA16-6 inputs, F14 save format).</summary>
public sealed class JsonTextFormatterTests
{
    private static string Format(string json, string indent, string newline, bool bom = false) =>
        Encoding.UTF8.GetString(JsonTextFormatter.Format(JsonNode.Parse(json)!, indent, newline, bom));

    [Fact]
    public void RoundTrip_NonAsciiNumbersAndSymbols_Unchanged()
    {
        const string Text =
            "{\n" +
            "  \"name\": \"미쿠 😀 初音ミク\",\n" +
            "  \"symbols\": \"<a href> & +1 'q'\",\n" +
            "  \"one\": 1.0,\n" +
            "  \"exp\": 1e3,\n" +
            "  \"big\": 18446744073709551616,\n" +
            "  \"negZero\": -0.0,\n" +
            "  \"flag\": true,\n" +
            "  \"none\": null,\n" +
            "  \"empty\": {},\n" +
            "  \"list\": [\n" +
            "    1,\n" +
            "    \"two\",\n" +
            "    []\n" +
            "  ]\n" +
            "}";
        Assert.Equal(Text, Format(Text, "  ", "\n"));
    }

    [Fact]
    public void BuiltinWriterWouldEscape_ThisOneDoesNot()
    {
        JsonNode node = JsonNode.Parse("{\"k\":\"미쿠<+>\"}")!;
        Assert.Contains("\\u", node.ToJsonString());
        Assert.Equal("{\"k\":\"미쿠<+>\"}", Encoding.UTF8.GetString(JsonTextFormatter.Format(node, string.Empty, string.Empty, false)));
    }

    [Fact]
    public void RoundTrip_CrlfAndFourSpaces()
    {
        const string Text = "{\r\n    \"hooks\": {\r\n        \"Stop\": [\r\n            {\r\n                \"a\": 1\r\n            }\r\n        ]\r\n    }\r\n}";
        Assert.Equal(Text, Format(Text, "    ", "\r\n"));
    }

    [Fact]
    public void RoundTrip_Tabs()
    {
        const string Text = "{\n\t\"a\": [\n\t\t1\n\t]\n}";
        Assert.Equal(Text, Format(Text, "\t", "\n"));
    }

    [Fact]
    public void KeyOrder_IsPreserved_AndNewKeysAppend()
    {
        JsonObject node = JsonNode.Parse("{\"z\":1,\"a\":2,\"m\":3}")!.AsObject();
        node["b"] = 4;
        Assert.Equal("{\"z\":1,\"a\":2,\"m\":3,\"b\":4}", Encoding.UTF8.GetString(JsonTextFormatter.Format(node, string.Empty, string.Empty, false)));
    }

    [Fact]
    public void Escapes_OnlyQuoteBackslashAndControls()
    {
        var node = new JsonObject { ["s"] = "q\"b\\n\nt\tc\u0001/é" };
        Assert.Equal("{\"s\":\"q\\\"b\\\\n\\nt\\tc\\u0001/é\"}", Encoding.UTF8.GetString(JsonTextFormatter.Format(node, string.Empty, string.Empty, false)));
    }

    [Fact]
    public void ClrValues_AreWritten()
    {
        var node = new JsonObject { ["l"] = long.MaxValue, ["d"] = 0.5, ["b"] = false, ["s"] = "한" };
        Assert.Equal("{\"l\":9223372036854775807,\"d\":0.5,\"b\":false,\"s\":\"한\"}", Encoding.UTF8.GetString(JsonTextFormatter.Format(node, string.Empty, string.Empty, false)));
    }

    [Fact]
    public void Bom_IsPrefixedOnlyWhenRequested()
    {
        byte[] with = JsonTextFormatter.Format(JsonNode.Parse("{}")!, "  ", "\n", true);
        byte[] without = JsonTextFormatter.Format(JsonNode.Parse("{}")!, "  ", "\n", false);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'{', (byte)'}' }, with);
        Assert.Equal(new byte[] { (byte)'{', (byte)'}' }, without);
    }
}
