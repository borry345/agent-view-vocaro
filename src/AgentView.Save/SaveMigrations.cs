using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using AgentView.Core.Types;

namespace AgentView.Save;

/// <summary>Save format version chain (F14). Steps[n] converts version n to n + 1 in place.</summary>
public static class SaveMigrations
{
    /// <summary>Version written by this build.</summary>
    public const int CurrentVersion = 3;

    private const string IdleCardHint = "onboarding_idle_card";

    /// <summary>Conversion steps keyed by source version.</summary>
    public static readonly IReadOnlyDictionary<int, Func<JsonObject, SaveDefaults, JsonObject>> Steps =
        new Dictionary<int, Func<JsonObject, SaveDefaults, JsonObject>>
        {
            [0] = MigrateV0ToV1,
            [1] = MigrateV1ToV2,
            [2] = MigrateV2ToV3,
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
    public static JsonObject Migrate(JsonObject raw, SaveDefaults? defaults = null)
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
            if (!Steps.TryGetValue(version, out Func<JsonObject, SaveDefaults, JsonObject>? step))
            {
                throw new InvalidOperationException("No migration step from save version " + version + ".");
            }

            current = step(current, defaults ?? new SaveDefaults());
            version++;
        }

        return current;
    }

    // Version 0 is the pre-release layout: identical to 1 except that ingest.last_ingest_ms did not exist
    // (it starts at the baseline time, R3). Hypothetical by design; it exercises the chain (TA14-1).
    private static JsonObject MigrateV0ToV1(JsonObject raw, SaveDefaults defaults)
    {
        if (raw["ingest"] is JsonObject ingest && !ingest.ContainsKey("last_ingest_ms"))
        {
            long firstRun = raw["first_run_ms"] is JsonValue fr && fr.TryGetValue(out long ms) ? ms : 0;
            ingest["last_ingest_ms"] = firstRun;
        }

        raw["save_version"] = 1;
        return raw;
    }

    // Settings part only: furniture and dorm keep the v1 shape until the dorm window work adds v3 -> v4 (P35).
    private static JsonObject MigrateV1ToV2(JsonObject raw, SaveDefaults defaults)
    {
        JsonObject settings = SettingsOf(raw);
        settings.Remove("scale");
        settings["band_locked"] ??= false;
        settings["hints_shown"] ??= new JsonArray();
        settings["export_desktop"] ??= false;
        raw["save_version"] = 2;
        return raw;
    }

    private static JsonObject MigrateV2ToV3(JsonObject raw, SaveDefaults defaults)
    {
        JsonObject settings = SettingsOf(raw);
        settings.Remove("overlay");
        settings["bar_scope"] = defaults.BarScope;
        settings["label_source"] = defaults.LabelSource;
        settings["tooltip"] = defaults.Tooltip;

        // The old position belonged to the horizontal band, so the vertical band starts at its default (P41).
        settings["band_pos"] = null;
        settings["band_stowed"] = false;

        // An already onboarded user must not get the onboarding idle card again.
        if (raw["onboarded"] is JsonValue onboarded && onboarded.TryGetValue(out bool done) && done)
        {
            JsonArray hints = settings["hints_shown"] as JsonArray ?? new JsonArray();
            if (!hints.Any(h => h is JsonValue v && v.TryGetValue(out string? id) && id == IdleCardHint))
            {
                hints.Add(IdleCardHint);
            }

            if (hints.Parent is null)
            {
                settings["hints_shown"] = hints;
            }
        }

        raw["tucked"] = new JsonObject { ["chars"] = new JsonArray(), ["null_sids"] = new JsonArray() };
        raw["on_leave"] = new JsonArray();
        raw["save_version"] = 3;
        return raw;
    }

    // A missing section is created; a section of the wrong type is left for the schema check to reject.
    private static JsonObject SettingsOf(JsonObject raw)
    {
        if (!raw.ContainsKey("settings"))
        {
            raw["settings"] = new JsonObject();
        }

        return raw["settings"] as JsonObject ?? throw new InvalidOperationException("settings is not an object.");
    }
}
