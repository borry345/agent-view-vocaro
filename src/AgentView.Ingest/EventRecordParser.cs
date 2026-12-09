using System;
using System.Collections.Generic;
using System.Text.Json;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>The only R10 line parser (EventReader and HookRecordContractTests).</summary>
public static class EventRecordParser
{
    /// <summary>Current R10 record version (v1 lines are still accepted).</summary>
    public const int Version = 2;

    /// <summary>
    /// Parses one R10 line into a HookEvent. Broken JSON, a non-object, an unknown v, a missing or mistyped ts/ev/sid, or a
    /// mistyped optional field returns null (never throws). Unknown keys are ignored.
    /// </summary>
    public static HookEvent? Parse(ReadOnlySpan<byte> line) => ParseDetailed(line).Event;

    /// <summary>Like Parse, and also reports the sid of a line that is complete JSON but breaks the record shape.</summary>
    public static ParseResult ParseDetailed(ReadOnlySpan<byte> line)
    {
        try
        {
            return ParseCore(line);
        }
        catch (JsonException)
        {
            return new ParseResult(null, null);
        }
        catch (InvalidOperationException)
        {
            return new ParseResult(null, null);
        }
    }

    private static ParseResult ParseCore(ReadOnlySpan<byte> line)
    {
        var none = new ParseResult(null, null);
        var reader = new Utf8JsonReader(line, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Disallow });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return none;
        }

        int? version = null;
        long? ts = null;
        string? ev = null;
        string? sid = null;
        string? aid = null;
        string? tool = null;
        string? cwd = null;
        string? pm = null;
        string? kind = null;
        int? hostPid = null;
        List<AncestorRef>? ancestors = null;
        string? agentType = null;
        string? sessionTitle = null;
        int? bgSubagents = null;
        bool valid = true;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                return none;
            }

            string name = reader.GetString() ?? string.Empty;
            if (!reader.Read())
            {
                return none;
            }

            bool ok = name switch
            {
                "v" => TryInt(ref reader, out version),
                "ts" => TryLong(ref reader, out ts),
                "ev" => TryText(ref reader, required: true, out ev),
                "sid" => TryText(ref reader, required: true, out sid),
                "aid" => TryText(ref reader, required: false, out aid),
                "tool" => TryText(ref reader, required: false, out tool),
                "cwd" => TryText(ref reader, required: false, out cwd),
                "pm" => TryText(ref reader, required: false, out pm),
                "kind" => TryText(ref reader, required: false, out kind),
                "host_pid" => TryNullableInt(ref reader, out hostPid),
                "ancestors" => TryAncestors(ref reader, out ancestors),
                "agent_type" => TryText(ref reader, required: false, out agentType),
                "session_title" => TryText(ref reader, required: false, out sessionTitle),
                "bg_subagents" => TryNullableInt(ref reader, out bgSubagents),
                _ => true,
            };

            // Consumes the rest of an unknown or mistyped object/array so the remaining keys (sid) are still read.
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray && !reader.TrySkip())
            {
                return none;
            }

            valid &= ok;
        }

        // Trailing tokens after the object make the line invalid.
        if (reader.TokenType != JsonTokenType.EndObject || reader.Read())
        {
            return none;
        }

        if (!valid || version is not (1 or Version) || ts is null || ev is null || sid is null)
        {
            return new ParseResult(null, string.IsNullOrEmpty(sid) ? null : sid);
        }

        var result = new HookEvent(ts.Value, ev, sid, aid, tool, cwd, pm, kind);
        if (version == Version)
        {
            result = result with
            {
                HostPid = hostPid,
                Ancestors = ancestors,
                AgentType = agentType,
                SessionTitle = sessionTitle,
                BgSubagents = bgSubagents,
            };
        }

        return new ParseResult(result, null);
    }

    private static bool TryNullableInt(ref Utf8JsonReader reader, out int? value)
    {
        value = null;
        return reader.TokenType == JsonTokenType.Null || TryInt(ref reader, out value);
    }

    /// <summary>[[pid, ct_ms or null], ...] or null. The whole array is consumed even when it has the wrong shape.</summary>
    private static bool TryAncestors(ref Utf8JsonReader reader, out List<AncestorRef>? value)
    {
        value = null;
        if (reader.TokenType == JsonTokenType.Null)
        {
            return true;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            return false;
        }

        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        var list = new List<AncestorRef>();
        foreach (JsonElement pair in doc.RootElement.EnumerateArray())
        {
            if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2
                || pair[0].ValueKind != JsonValueKind.Number || !pair[0].TryGetInt32(out int pid))
            {
                return false;
            }

            long? createdMs = null;
            if (pair[1].ValueKind == JsonValueKind.Number && pair[1].TryGetInt64(out long ms))
            {
                createdMs = ms;
            }
            else if (pair[1].ValueKind != JsonValueKind.Null)
            {
                return false;
            }

            list.Add(new AncestorRef(pid, createdMs));
        }

        value = list;
        return true;
    }

    private static bool TryInt(ref Utf8JsonReader reader, out int? value)
    {
        value = null;
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out int v))
        {
            return false;
        }

        value = v;
        return true;
    }

    private static bool TryLong(ref Utf8JsonReader reader, out long? value)
    {
        value = null;
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out long v))
        {
            return false;
        }

        value = v;
        return true;
    }

    private static bool TryText(ref Utf8JsonReader reader, bool required, out string? value)
    {
        value = null;
        if (reader.TokenType == JsonTokenType.String)
        {
            value = reader.GetString();
            return true;
        }

        return !required && reader.TokenType == JsonTokenType.Null;
    }
}
