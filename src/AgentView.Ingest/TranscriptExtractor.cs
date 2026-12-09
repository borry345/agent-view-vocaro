using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using AgentView.Core.Logging;
using AgentView.Core.Numerics;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>
/// R12 single owner for transcript lines and R2 single owner for usage totals. Only the TECH_SPEC 2.2 allow-listed keys are
/// read with TryGetProperty; body fields (text, input, thinking, content strings) are never touched, toolDenialKind and
/// interruptedMessageId become key-presence booleans, and the JsonDocument is disposed before returning.
/// </summary>
public static class TranscriptExtractor
{
    internal const string AskToolName = "AskUserQuestion";

    private static int _saturationLogged;

    /// <summary>
    /// R2: weighted sum of the four direct integer properties of usage (input, output, cache creation, cache read). Nested
    /// objects are never searched. Missing, non-integer or negative values count as 0; products and sums saturate at
    /// long.MaxValue (one warning per process, category Ingest).
    /// </summary>
    public static long UsageTotal(JsonElement usage, TokenWeights weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        if (usage.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        bool saturated = false;
        long total = 0;
        total = AddWeighted(total, usage, "input_tokens", weights.InputTokens, ref saturated);
        total = AddWeighted(total, usage, "output_tokens", weights.OutputTokens, ref saturated);
        total = AddWeighted(total, usage, "cache_creation_input_tokens", weights.CacheCreationInputTokens, ref saturated);
        total = AddWeighted(total, usage, "cache_read_input_tokens", weights.CacheReadInputTokens, ref saturated);
        if (saturated && Interlocked.Exchange(ref _saturationLogged, 1) == 0)
        {
            AppLog.Write(LogLevel.Warn, "Ingest", "Token usage total saturated at long.MaxValue (logged once per process).");
        }

        return total;
    }

    /// <summary>Parses one transcript line into an allow-listed Record; null when the line is not a JSON object.</summary>
    internal static Record? Extract(ReadOnlyMemory<byte> line, TokenWeights weights)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string type = Text(root, "type") ?? string.Empty;
            if (type != "assistant" && type != "user" && type != "system")
            {
                return Record.Skipped(type);
            }

            string? messageId = null;
            string? stopReason = null;
            long? usageTotal = null;
            var content = new List<ContentRef>();
            var asks = new List<(string ToolUseId, IReadOnlyList<AskQuestion> Questions)>();
            if (root.TryGetProperty("message", out JsonElement message) && message.ValueKind == JsonValueKind.Object)
            {
                messageId = Text(message, "id");
                stopReason = Text(message, "stop_reason");
                if (message.TryGetProperty("usage", out JsonElement usage) && usage.ValueKind == JsonValueKind.Object)
                {
                    usageTotal = UsageTotal(usage, weights);
                }

                if (message.TryGetProperty("content", out JsonElement blocks) && blocks.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement block in blocks.EnumerateArray())
                    {
                        if (block.ValueKind == JsonValueKind.Object)
                        {
                            var item = new ContentRef(Text(block, "type"), Text(block, "name"), Text(block, "id"), Text(block, "tool_use_id"));
                            content.Add(item);
                            if (item is { Type: "tool_use", Name: AskToolName, Id: not null } && Questions(block) is { Count: > 0 } questions)
                            {
                                asks.Add((item.Id, questions));
                            }
                        }
                    }
                }
            }

            return new Record(
                type,
                Text(root, "sessionId"),
                Timestamp(root),
                Text(root, "cwd"),
                root.TryGetProperty("isSidechain", out JsonElement side) && side.ValueKind == JsonValueKind.True,
                Text(root, "agentId"),
                messageId,
                stopReason,
                usageTotal,
                content,
                root.TryGetProperty("toolDenialKind", out _),
                root.TryGetProperty("interruptedMessageId", out _),
                Text(root, "entrypoint"),
                Text(root, "subtype"))
            {
                Asks = asks.Count == 0 ? Array.Empty<(string, IReadOnlyList<AskQuestion>)>() : asks,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The one body read allowed (F15 extension 1): AskUserQuestion questions and option labels.</summary>
    private static List<AskQuestion> Questions(JsonElement block)
    {
        var result = new List<AskQuestion>();
        if (!block.TryGetProperty("input", out JsonElement input) || input.ValueKind != JsonValueKind.Object
            || !input.TryGetProperty("questions", out JsonElement questions) || questions.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (JsonElement question in questions.EnumerateArray())
        {
            if (question.ValueKind != JsonValueKind.Object || Text(question, "question") is not string text)
            {
                continue;
            }

            var options = new List<string>();
            if (question.TryGetProperty("options", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement option in list.EnumerateArray())
                {
                    if (option.ValueKind == JsonValueKind.Object && Text(option, "label") is string label)
                    {
                        options.Add(label);
                    }
                }
            }

            result.Add(new AskQuestion(text, options));
        }

        return result;
    }

    private static long AddWeighted(long total, JsonElement usage, string key, int weight, ref bool saturated)
    {
        long count = 0;
        if (usage.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.Number)
        {
            if (value.TryGetInt64(out long v))
            {
                count = Math.Max(0, v);
            }
            else if (value.TryGetDouble(out double d) && d >= long.MaxValue)
            {
                count = long.MaxValue;
                saturated = true;
            }
        }

        long product = SaturatingMath.Multiply(count, Math.Max(0, weight), out bool productSaturated);
        long sum = SaturatingMath.Add(total, product, out bool sumSaturated);
        saturated |= productSaturated || sumSaturated;
        return sum;
    }

    private static long? Timestamp(JsonElement root)
    {
        string? text = Text(root, "timestamp");
        if (text is null
            || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset value))
        {
            return null;
        }

        return value.ToUnixTimeMilliseconds();
    }

    private static string? Text(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>Allow-listed content block fields: type, name, id, tool_use_id.</summary>
    internal sealed record ContentRef(string? Type, string? Name, string? Id, string? ToolUseId);

    /// <summary>
    /// Allow-listed view of one transcript line. HasToolDenial / HasInterrupted are key presence only (K7). Entrypoint is a
    /// runtime-only headless hint and must never reach the save or logs.
    /// </summary>
    internal sealed record Record(
        string Type,
        string? SessionId,
        long? Ts,
        string? Cwd,
        bool IsSidechain,
        string? AgentId,
        string? MessageId,
        string? StopReason,
        long? UsageTotal,
        IReadOnlyList<ContentRef> Content,
        bool HasToolDenial,
        bool HasInterrupted,
        string? Entrypoint,
        string? Subtype)
    {
        /// <summary>Open question contents of this line (memory only).</summary>
        public IReadOnlyList<(string ToolUseId, IReadOnlyList<AskQuestion> Questions)> Asks { get; init; } =
            Array.Empty<(string, IReadOnlyList<AskQuestion>)>();

        /// <summary>A record of a type the app does not use (only Type is kept).</summary>
        public static Record Skipped(string type) =>
            new(type, null, null, null, false, null, null, null, null, Array.Empty<ContentRef>(), false, false, null, null);
    }
}
