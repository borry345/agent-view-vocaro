using System;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class TranscriptExtractorTests
{
    private static TranscriptExtractor.Record? Extract(string line) =>
        TranscriptExtractor.Extract(Encoding.UTF8.GetBytes(line), TestSupport.Ones);

    private static long Usage(string json, TokenWeights? weights = null)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return TranscriptExtractor.UsageTotal(doc.RootElement, weights ?? TestSupport.Ones);
    }

    [Fact]
    public void Assistant_KeepsOnlyAllowListedFields_TA15_2()
    {
        string line = TestSupport.Assistant("s1", "msg_1", TestSupport.Day0Ms, 10, 20, 3, 4, askId: "toolu_ask");

        TranscriptExtractor.Record record = Assert.IsType<TranscriptExtractor.Record>(Extract(line));

        Assert.Equal("assistant", record.Type);
        Assert.Equal("s1", record.SessionId);
        Assert.Equal(TestSupport.Day0Ms, record.Ts);
        Assert.Equal("msg_1", record.MessageId);
        Assert.Equal(37, record.UsageTotal);
        Assert.Contains(record.Content, c => c.Type == "tool_use" && c.Name == "AskUserQuestion" && c.Id == "toolu_ask");
        Assert.DoesNotContain(TestSupport.BodyMarker, record.ToString(), StringComparison.Ordinal);
        foreach (TranscriptExtractor.ContentRef block in record.Content)
        {
            Assert.DoesNotContain(TestSupport.BodyMarker, block.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void User_K7KeysAreBooleansOnly_ValuesNeverKept_TA1_15()
    {
        TranscriptExtractor.Record? a = Extract(TestSupport.User("s1", 5, "toolu_1", denial: "user-reject", interrupted: "msg_x"));
        TranscriptExtractor.Record? b = Extract(TestSupport.User("s1", 5, "toolu_1", denial: "SOMETHING-ELSE", interrupted: "msg_other"));

        Assert.NotNull(a);
        Assert.True(a!.HasToolDenial);
        Assert.True(a.HasInterrupted);
        // Changing the values of the K7 keys does not change the parser output.
        TranscriptExtractor.ContentRef[] none = Array.Empty<TranscriptExtractor.ContentRef>();
        Assert.Equal(a with { Content = none }, b! with { Content = none });
        Assert.Equal(a.Content, b.Content);
        Assert.DoesNotContain("user-reject", a.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("msg_x", a.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(TestSupport.BodyMarker, a.ToString(), StringComparison.Ordinal);
        Assert.Equal("toolu_1", a.Content[0].ToolUseId);
    }

    [Fact]
    public void UsageTotal_ReadsTopLevelFourKeysOnly_R2()
    {
        // Nested iterations and cache_creation objects repeat the keys; they must not be added.
        Assert.Equal(1 + 2 + 3 + 4, Usage("{\"input_tokens\":1,\"output_tokens\":2,\"cache_creation_input_tokens\":3,\"cache_read_input_tokens\":4," +
                                          "\"iterations\":[{\"input_tokens\":1000}],\"cache_creation\":{\"cache_read_input_tokens\":5000}}"));
    }

    [Fact]
    public void UsageTotal_MissingNegativeAndNonInteger_CountAsZero()
    {
        Assert.Equal(7, Usage("{\"input_tokens\":7,\"output_tokens\":-5,\"cache_read_input_tokens\":\"9\",\"cache_creation_input_tokens\":1.5}"));
        Assert.Equal(0, Usage("{}"));
        Assert.Equal(0, Usage("[1]"));
    }

    [Fact]
    public void UsageTotal_AppliesWeights_AndSaturates()
    {
        Assert.Equal(2 * 1 + 3 * 2, Usage("{\"input_tokens\":1,\"output_tokens\":2}", new TokenWeights(2, 3, 0, 0)));
        Assert.Equal(long.MaxValue, Usage("{\"input_tokens\":9223372036854775807,\"output_tokens\":9223372036854775807}"));
        Assert.Equal(long.MaxValue, Usage("{\"input_tokens\":9223372036854775807}", new TokenWeights(1000, 1, 1, 1)));
        Assert.Equal(long.MaxValue, Usage("{\"input_tokens\":1e30}"));
    }

    [Fact]
    public void BrokenAndOtherTypes()
    {
        Assert.Null(Extract("{not json"));
        Assert.Null(Extract("[]"));
        TranscriptExtractor.Record? other = Extract("{\"type\":\"attachment\",\"attachment\":\"" + TestSupport.BodyMarker + "\"}");
        Assert.Equal("attachment", other!.Type);
        Assert.Null(other.SessionId);
    }

    [Fact]
    public void System_SubtypeAndEntrypoint()
    {
        TranscriptExtractor.Record? record = Extract(TestSupport.System("s1", 9, "turn_duration"));

        Assert.Equal("turn_duration", record!.Subtype);
        Assert.Equal("cli", Extract(TestSupport.User("s1", 1))!.Entrypoint);
    }
}
