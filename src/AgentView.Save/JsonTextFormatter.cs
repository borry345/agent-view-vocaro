using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentView.Save;

/// <summary>
/// Shared JSON text writer (F14, F16): keeps key order, writes parsed numbers with their original text and escapes only
/// quote, backslash and control characters (no \uXXXX for non-ASCII, '+', '&lt;' or '&amp;'). No trailing newline is added.
/// </summary>
public static class JsonTextFormatter
{
    private static readonly byte[] Bom = { 0xEF, 0xBB, 0xBF };

    /// <summary>Formats node with the given indent unit and newline; an empty newline produces compact output.</summary>
    public static byte[] Format(JsonNode node, string indent, string newline, bool bom)
    {
        ArgumentNullException.ThrowIfNull(indent);
        ArgumentNullException.ThrowIfNull(newline);
        var sb = new StringBuilder();
        WriteNode(sb, node, indent, newline, 0);
        byte[] text = Encoding.UTF8.GetBytes(sb.ToString());
        if (!bom)
        {
            return text;
        }

        byte[] result = new byte[Bom.Length + text.Length];
        Bom.CopyTo(result, 0);
        text.CopyTo(result, Bom.Length);
        return result;
    }

    private static void WriteNode(StringBuilder sb, JsonNode? node, string indent, string newline, int depth)
    {
        switch (node)
        {
            case null:
                sb.Append("null");
                break;
            case JsonObject obj:
                WriteObject(sb, obj, indent, newline, depth);
                break;
            case JsonArray array:
                WriteArray(sb, array, indent, newline, depth);
                break;
            case JsonValue value:
                WriteValue(sb, value);
                break;
            default:
                throw new NotSupportedException("Unknown JsonNode type " + node.GetType().Name + ".");
        }
    }

    private static void WriteObject(StringBuilder sb, JsonObject obj, string indent, string newline, int depth)
    {
        if (obj.Count == 0)
        {
            sb.Append("{}");
            return;
        }

        string separator = newline.Length > 0 ? ": " : ":";
        sb.Append('{');
        bool first = true;
        foreach (KeyValuePair<string, JsonNode?> pair in obj)
        {
            if (!first)
            {
                sb.Append(',');
            }

            first = false;
            sb.Append(newline);
            AppendIndent(sb, indent, depth + 1);
            AppendString(sb, pair.Key);
            sb.Append(separator);
            WriteNode(sb, pair.Value, indent, newline, depth + 1);
        }

        sb.Append(newline);
        AppendIndent(sb, indent, depth);
        sb.Append('}');
    }

    private static void WriteArray(StringBuilder sb, JsonArray array, string indent, string newline, int depth)
    {
        if (array.Count == 0)
        {
            sb.Append("[]");
            return;
        }

        sb.Append('[');
        for (int i = 0; i < array.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            sb.Append(newline);
            AppendIndent(sb, indent, depth + 1);
            WriteNode(sb, array[i], indent, newline, depth + 1);
        }

        sb.Append(newline);
        AppendIndent(sb, indent, depth);
        sb.Append(']');
    }

    private static void WriteValue(StringBuilder sb, JsonValue value)
    {
        if (value.TryGetValue(out JsonElement element))
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    AppendString(sb, element.GetString() ?? string.Empty);
                    return;
                case JsonValueKind.Number:
                    // Original token text: 1.0, 1e3 and integers beyond 2^63 stay as written.
                    sb.Append(element.GetRawText());
                    return;
                case JsonValueKind.True:
                    sb.Append("true");
                    return;
                case JsonValueKind.False:
                    sb.Append("false");
                    return;
                case JsonValueKind.Null:
                    sb.Append("null");
                    return;
                default:
                    WriteNode(sb, JsonNode.Parse(element.GetRawText()), string.Empty, string.Empty, 0);
                    return;
            }
        }

        switch (value.GetValueKind())
        {
            case JsonValueKind.String:
                AppendString(sb, value.TryGetValue(out string? s) ? s : ParseString(value.ToJsonString()));
                return;
            case JsonValueKind.True:
                sb.Append("true");
                return;
            case JsonValueKind.False:
                sb.Append("false");
                return;
            case JsonValueKind.Null:
                sb.Append("null");
                return;
            default:
                // Numbers created from CLR values carry no escaping concerns.
                sb.Append(value.ToJsonString());
                return;
        }
    }

    private static string ParseString(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.GetString() ?? string.Empty;
    }

    private static void AppendIndent(StringBuilder sb, string indent, int depth)
    {
        for (int i = 0; i < depth; i++)
        {
            sb.Append(indent);
        }
    }

    private static void AppendString(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                case '\b':
                    sb.Append("\\b");
                    break;
                case '\f':
                    sb.Append("\\f");
                    break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }

                    break;
            }
        }

        sb.Append('"');
    }
}
