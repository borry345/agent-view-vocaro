using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentView.TestKit;

/// <summary>
/// Semantic comparison of two JSON trees (TA16-1): same object key sets (order ignored), same array order, numbers compared
/// by value (raw text when beyond decimal range), strings ordinal.
/// </summary>
public static class JsonTreeAssert
{
    /// <summary>Throws JsonTreeAssertException naming the first difference.</summary>
    public static void Equal(JsonNode? expected, JsonNode? actual)
    {
        if (!AreEqual(expected, actual, out string difference))
        {
            throw new JsonTreeAssertException(difference);
        }
    }

    /// <summary>Returns true when equal; otherwise difference describes the first differing path.</summary>
    public static bool AreEqual(JsonNode? expected, JsonNode? actual, out string difference)
    {
        difference = Compare(expected, actual, "$") ?? string.Empty;
        return difference.Length == 0;
    }

    private static string? Compare(JsonNode? expected, JsonNode? actual, string path)
    {
        if (expected is null || actual is null)
        {
            return expected is null && actual is null ? null : path + ": one side is null";
        }

        switch (expected)
        {
            case JsonObject eo:
                if (actual is not JsonObject ao)
                {
                    return path + ": expected object";
                }

                var expectedKeys = eo.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
                var actualKeys = ao.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
                if (!expectedKeys.SequenceEqual(actualKeys, StringComparer.Ordinal))
                {
                    return path + ": key sets differ (" + string.Join(",", expectedKeys) + " vs " + string.Join(",", actualKeys) + ")";
                }

                foreach (string key in expectedKeys)
                {
                    string? diff = Compare(eo[key], ao[key], path + "." + key);
                    if (diff is not null)
                    {
                        return diff;
                    }
                }

                return null;
            case JsonArray ea:
                if (actual is not JsonArray aa)
                {
                    return path + ": expected array";
                }

                if (ea.Count != aa.Count)
                {
                    return path + ": array lengths differ (" + ea.Count + " vs " + aa.Count + ")";
                }

                for (int i = 0; i < ea.Count; i++)
                {
                    string? diff = Compare(ea[i], aa[i], path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]");
                    if (diff is not null)
                    {
                        return diff;
                    }
                }

                return null;
            default:
                return CompareValues((JsonValue)expected, actual, path);
        }
    }

    private static string? CompareValues(JsonValue expected, JsonNode actual, string path)
    {
        if (actual is not JsonValue av)
        {
            return path + ": expected a value";
        }

        JsonValueKind kind = expected.GetValueKind();
        if (kind != av.GetValueKind())
        {
            return path + ": value kinds differ (" + kind + " vs " + av.GetValueKind() + ")";
        }

        string left = expected.ToJsonString();
        string right = av.ToJsonString();
        if (kind == JsonValueKind.Number
            && decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal x)
            && decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal y))
        {
            return x == y ? null : path + ": numbers differ (" + left + " vs " + right + ")";
        }

        if (kind == JsonValueKind.String)
        {
            return string.Equals(expected.GetValue<string>(), av.GetValue<string>(), StringComparison.Ordinal)
                ? null
                : path + ": strings differ";
        }

        return string.Equals(left, right, StringComparison.Ordinal) ? null : path + ": values differ (" + left + " vs " + right + ")";
    }
}
