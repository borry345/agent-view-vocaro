using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AgentView.Core.Types;

namespace AgentView.Core.Control;

/// <summary>What a permission request is about, as the hook sent it. Memory only: never saved or logged (F15).</summary>
public sealed record AskSummary(string Sid, string? Aid, string Tool, long Ts, string? Summary,
                                IReadOnlyList<AskQuestion>? Questions = null);

/// <summary>The latest summary of each unit, shown while that same request is waiting.</summary>
public sealed class AskSummaries
{
    private readonly Dictionary<(string Sid, string? Aid), AskSummary> _latest = new();

    /// <summary>The pipe of one data folder (LOCALAPPDATA\agentview); the hook builds the same name.</summary>
    public static string PipeName(string rootDir)
    {
        ArgumentNullException.ThrowIfNull(rootDir);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rootDir.ToUpperInvariant()));
        return "agentview-ask-" + Convert.ToHexString(hash).Substring(0, 16);
    }

    /// <summary>One pipe line, or null when it is not a complete record.</summary>
    public static AskSummary? Parse(string line)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string? Text(string name) =>
                root.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            string? summary = Text("summary");
            IReadOnlyList<AskQuestion>? questions = QuestionsOf(root);
            return Text("sid") is { } sid && Text("tool") is { } tool && (summary is not null || questions is not null)
                   && root.TryGetProperty("ts", out JsonElement ts) && ts.ValueKind == JsonValueKind.Number && ts.TryGetInt64(out long at)
                ? new AskSummary(sid, Text("aid"), tool, at, summary, questions)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<AskQuestion>? QuestionsOf(JsonElement root)
    {
        if (!root.TryGetProperty("questions", out JsonElement list) || list.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var result = new List<AskQuestion>();
        foreach (JsonElement item in list.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("question", out JsonElement text) && text.ValueKind == JsonValueKind.String
                && item.TryGetProperty("options", out JsonElement options) && options.ValueKind == JsonValueKind.Array)
            {
                result.Add(new AskQuestion(text.GetString()!, options.EnumerateArray()
                    .Where(o => o.ValueKind == JsonValueKind.String).Select(o => o.GetString()!).ToList()));
            }
        }

        return result.Count == 0 ? null : result;
    }

    public void Put(AskSummary ask)
    {
        ArgumentNullException.ThrowIfNull(ask);
        _latest[(ask.Sid, ask.Aid)] = ask;
    }

    /// <summary>The line for the request this unit is waiting on since sinceMs, or null.</summary>
    public string? For(string sid, string? aid, string? tool, long sinceMs) => Find(sid, aid, tool, sinceMs)?.Summary;

    /// <summary>The questions this unit has been waiting on since sinceMs, or null.</summary>
    public IReadOnlyList<AskQuestion>? QuestionsFor(string sid, string? aid, long sinceMs) =>
        Find(sid, aid, "AskUserQuestion", sinceMs)?.Questions;

    private AskSummary? Find(string sid, string? aid, string? tool, long sinceMs) =>
        _latest.TryGetValue((sid, aid), out AskSummary? ask) && ask.Tool == tool && ask.Ts >= sinceMs ? ask : null;
}
