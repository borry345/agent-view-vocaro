using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace AgentView.Save;

/// <summary>Save format version chain (F14). Steps[n] converts version n to n + 1 in place.</summary>
public static class SaveMigrations
{
    /// <summary>Version written by this build.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Conversion steps keyed by source version.</summary>
    public static readonly IReadOnlyDictionary<int, Func<JsonObject, JsonObject>> Steps =
        new Dictionary<int, Func<JsonObject, JsonObject>>
        {
            [0] = MigrateV0ToV1,
        };

    /// <summary>Reads save_version (missing or non-integer = -1).</summary>
    public static int VersionOf(JsonObject raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        if (raw["save_version"] is not JsonValue value)
        {
            return -1;
        }

        if (value.TryGetValue(out int version))
        {
            return version;
        }

        if (value.TryGetValue(out long big))
        {
            return big > int.MaxValue ? int.MaxValue : -1;
        }

        return -1;
    }

    /// <summary>Applies steps from the stored version up to CurrentVersion. Throws when a step is missing or the version is newer.</summary>
    public static JsonObject Migrate(JsonObject raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        int version = VersionOf(raw);
        if (version > CurrentVersion)
        {
            throw new InvalidOperationException("Save version " + version + " is newer than " + CurrentVersion + ".");
        }

        JsonObject current = raw;
        while (version < CurrentVersion)
        {
            if (!Steps.TryGetValue(version, out Func<JsonObject, JsonObject>? step))
            {
                throw new InvalidOperationException("No migration step from save version " + version + ".");
            }

            current = step(current);
            version++;
        }

        return current;
    }

    // Version 0 is the pre-release layout: identical to 1 except that ingest.last_ingest_ms did not exist
    // (it starts at the baseline time, R3). Hypothetical by design; it exercises the chain (TA14-1).
    private static JsonObject MigrateV0ToV1(JsonObject raw)
    {
        if (raw["ingest"] is JsonObject ingest && !ingest.ContainsKey("last_ingest_ms"))
        {
            long firstRun = raw["first_run_ms"] is JsonValue fr && fr.TryGetValue(out long ms) ? ms : 0;
            ingest["last_ingest_ms"] = firstRun;
        }

        raw["save_version"] = 1;
        return raw;
    }
}
