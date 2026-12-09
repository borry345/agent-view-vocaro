using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentView.Save;

/// <summary>
/// Writes a freshly serialized SaveModel into the retained save tree in place (F14 unknown field preservation):
/// unknown keys and their positions survive, unchanged numbers keep their original text, map-like sections drop removed keys.
/// </summary>
internal static class SaveTreeMerge
{
    // Sections whose keys are data (ids), not schema: keys missing from the model are removed.
    private static readonly HashSet<string> MapPaths = new(StringComparer.Ordinal)
    {
        "characters", "items", "session_links", "folder_regulars", "cheer_cooldowns", "last_big_gift_ms",
        "streaks", "streaks/*", "ingest/transcript_cursors", "ingest/seen_ids",
    };

    // Sections replaced wholesale because their shape can switch (event cursor plan 1 / plan 2).
    private static readonly HashSet<string> ReplacePaths = new(StringComparer.Ordinal) { "ingest/event_cursor" };

    internal static void MergeObject(JsonObject target, JsonObject source, string path)
    {
        foreach (KeyValuePair<string, JsonNode?> pair in source.ToList())
        {
            string childPath = path.Length == 0 ? pair.Key : path + "/" + pair.Key;
            bool had = target.TryGetPropertyValue(pair.Key, out JsonNode? existing);
            JsonNode? merged = had ? MergeValue(existing, pair.Value, childPath) : Clone(pair.Value);
            if (!had || !ReferenceEquals(merged, existing))
            {
                target[pair.Key] = merged;
            }
        }
    }

    private static void MergeMap(JsonObject target, JsonObject source, string path)
    {
        foreach (string key in target.Select(p => p.Key).Where(k => !source.ContainsKey(k)).ToList())
        {
            target.Remove(key);
        }

        string childPath = path + "/*";
        foreach (KeyValuePair<string, JsonNode?> pair in source.ToList())
        {
            bool had = target.TryGetPropertyValue(pair.Key, out JsonNode? existing);
            JsonNode? merged = had ? MergeValue(existing, pair.Value, childPath) : Clone(pair.Value);
            if (!had || !ReferenceEquals(merged, existing))
            {
                target[pair.Key] = merged;
            }
        }
    }

    private static void MergeArray(JsonArray target, JsonArray source, string path)
    {
        string childPath = path + "/[]";
        int common = Math.Min(target.Count, source.Count);
        for (int i = 0; i < common; i++)
        {
            JsonNode? existing = target[i];
            JsonNode? merged = MergeValue(existing, source[i], childPath);
            if (!ReferenceEquals(merged, existing))
            {
                target[i] = merged;
            }
        }

        while (target.Count > source.Count)
        {
            target.RemoveAt(target.Count - 1);
        }

        for (int i = common; i < source.Count; i++)
        {
            target.Add(Clone(source[i]));
        }
    }

    private static JsonNode? MergeValue(JsonNode? existing, JsonNode? incoming, string path)
    {
        if (ReplacePaths.Contains(path))
        {
            return SameTree(existing, incoming) ? existing : Clone(incoming);
        }

        switch (incoming)
        {
            case null:
                return null;
            case JsonObject incomingObject when existing is JsonObject existingObject:
                if (MapPaths.Contains(path))
                {
                    MergeMap(existingObject, incomingObject, path);
                }
                else
                {
                    MergeObject(existingObject, incomingObject, path);
                }

                return existing;
            case JsonArray incomingArray when existing is JsonArray existingArray:
                MergeArray(existingArray, incomingArray, path);
                return existing;
            case JsonValue incomingValue when existing is JsonValue existingValue:
                return SameScalar(existingValue, incomingValue) ? existing : Clone(incoming);
            default:
                return Clone(incoming);
        }
    }

    private static bool SameTree(JsonNode? a, JsonNode? b)
    {
        if (a is null || b is null)
        {
            return a is null && b is null;
        }

        return JsonNode.DeepEquals(a, b);
    }

    private static bool SameScalar(JsonValue a, JsonValue b)
    {
        JsonValueKind kind = a.GetValueKind();
        if (kind != b.GetValueKind())
        {
            return false;
        }

        if (kind == JsonValueKind.Number)
        {
            string left = a.ToJsonString();
            string right = b.ToJsonString();
            if (decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal x)
                && decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal y))
            {
                return x == y;
            }

            return string.Equals(left, right, StringComparison.Ordinal);
        }

        return JsonNode.DeepEquals(a, b);
    }

    private static JsonNode? Clone(JsonNode? node) => node?.DeepClone();
}
