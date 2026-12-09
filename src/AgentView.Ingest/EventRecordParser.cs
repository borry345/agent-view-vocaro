using System;
using System.Text.Json;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>The only R10 line parser (EventReader and HookRecordContractTests).</summary>
public static class EventRecordParser
{
    /// <summary>Current R10 record version.</summary>
    public const int Version = 1;

    /// <summary>
    /// Parses one R10 line into a HookEvent. Broken JSON, a non-object, v != 1, a missing or mistyped ts/ev/sid, or a
    /// mistyped optional field returns null (never throws). Unknown keys are ignored.
    /// </summary>
    public static HookEvent? Parse(ReadOnlySpan<byte> line)
    {
        try
        {
            return ParseCore(line);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static HookEvent? ParseCore(ReadOnlySpan<byte> line)
    {
        var reader = new Utf8JsonReader(line, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Disallow });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return null;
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
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                return null;
            }

            string name = reader.GetString() ?? string.Empty;
            if (!reader.Read())
            {
                return null;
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
                _ => reader.TrySkip(),
            };
            if (!ok)
            {
                return null;
            }
        }

        // Trailing tokens after the object make the line invalid.
        if (reader.TokenType != JsonTokenType.EndObject || reader.Read())
        {
            return null;
        }

        if (version != Version || ts is null || ev is null || sid is null)
        {
            return null;
        }

        return new HookEvent(ts.Value, ev, sid, aid, tool, cwd, pm, kind);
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
