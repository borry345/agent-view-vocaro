using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Core.Io;
using AgentView.Core.Logging;
using AgentView.Core.Time;
using AgentView.Core.Types;
using AgentView.Data;

namespace AgentView.Save;

/// <summary>
/// save.json load (F14 start order: save, then bak, then fresh) and in-place save that preserves unknown fields.
/// Corrupt files are kept as save.corrupt-YYYYMMDD-HHMMSS.json (UTC from the injected clock).
/// </summary>
public sealed class SaveStore
{
    /// <summary>Notice key when the save was restored from the backup.</summary>
    public const string NoticeRestored = "save.notice.restored";

    /// <summary>Notice key when both files were unreadable and a fresh start follows.</summary>
    public const string NoticeCorruptFresh = "save.notice.corrupt_fresh";

    /// <summary>Notice key when the save comes from a newer app version.</summary>
    public const string NoticeTooNew = "save.notice.too_new";

    private const string LogCategory = "Base";
    private const int MoveRetries = 5;

    private readonly IClockSource _clock;
    private readonly IFileMover _mover;
    private readonly int _retryMs;
    private readonly SaveDefaults _defaults;
    private string? _savePath;
    private JsonObject? _tree;
    private bool _readOnly;

    /// <summary>Creates a store; clock names corrupt copies, mover performs atomic replacement.</summary>
    public SaveStore(IClockSource clock, IFileMover mover)
        : this(clock, mover, 100)
    {
    }

    /// <summary>Same as the two-argument constructor with a custom move retry delay (tests pass 0).</summary>
    public SaveStore(IClockSource clock, IFileMover mover, int retryMs, SaveDefaults? defaults = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(mover);
        _clock = clock;
        _mover = mover;
        _retryMs = Math.Max(0, retryMs);
        _defaults = defaults ?? new SaveDefaults();
    }

    /// <summary>Backup path next to the save (save.bak.json).</summary>
    public static string BakPathOf(string savePath) => Path.Combine(DirOf(savePath), "save.bak.json");

    /// <summary>Runs the F14 start order. Never modifies files when the save or backup is newer than this build.</summary>
    public LoadResult Load(Paths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _savePath = paths.SavePath;
        _tree = null;
        _readOnly = false;
        string savePath = paths.SavePath;
        string bakPath = BakPathOf(savePath);

        Candidate save = Inspect(savePath);
        if (save.TooNew)
        {
            return TooNew();
        }

        if (save.Valid)
        {
            CommitPrimary(save, savePath, bakPath);
            _tree = save.Tree;
            AppLog.Write(LogLevel.Info, LogCategory, "Save loaded.");
            return new LoadResult(save.Model, LoadStatus.Ok, null);
        }

        Candidate bak = Inspect(bakPath);
        if (bak.TooNew)
        {
            return TooNew();
        }

        if (bak.Valid)
        {
            if (save.Exists)
            {
                PreserveCorrupt(savePath, "save.corrupt-");
            }

            // The backup itself stays untouched; the save is rebuilt from it.
            byte[] content = bak.Migrated ? Serialize(bak.Tree!) : bak.Bytes!;
            if (!AtomicFile.Write(savePath, content, _mover, MoveRetries, _retryMs))
            {
                AppLog.Write(LogLevel.Warn, LogCategory, "Restored save could not be written yet; will retry on next save.");
            }

            _tree = bak.Tree;
            AppLog.Write(LogLevel.Warn, LogCategory, "Save restored from backup.");
            return new LoadResult(bak.Model, LoadStatus.Restored, NoticeRestored);
        }

        if (save.Exists)
        {
            PreserveCorrupt(savePath, "save.corrupt-");
        }

        if (bak.Exists)
        {
            PreserveCorrupt(bakPath, "save.bak.corrupt-");
        }

        bool hadFiles = save.Exists || bak.Exists;
        AppLog.Write(hadFiles ? LogLevel.Warn : LogLevel.Info, LogCategory, hadFiles ? "Save and backup unreadable; fresh start." : "No save; fresh start.");
        return new LoadResult(null, LoadStatus.Fresh, hadFiles ? NoticeCorruptFresh : null);
    }

    /// <summary>Writes the model into the retained tree and atomically replaces save.json. Returns false on I/O failure.</summary>
    public bool Save(SaveModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (_savePath is null)
        {
            throw new InvalidOperationException("SaveStore.Load must run before Save.");
        }

        if (_readOnly)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Save skipped: the stored save is newer than this build.");
            return false;
        }

        JsonObject incoming = JsonSerializer.SerializeToNode(model, SaveJson.Options) as JsonObject
            ?? throw new InvalidOperationException("SaveModel did not serialize to an object.");
        if (_tree is null)
        {
            _tree = incoming;
        }
        else
        {
            SaveTreeMerge.MergeObject(_tree, incoming, string.Empty);
        }

        bool ok = AtomicFile.Write(_savePath, Serialize(_tree), _mover, MoveRetries, _retryMs);
        if (!ok)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Save write failed after retries.");
        }

        return ok;
    }

    private static byte[] Serialize(JsonObject tree)
    {
        byte[] body = JsonTextFormatter.Format(tree, "  ", "\n", bom: false);
        byte[] result = new byte[body.Length + 1];
        body.CopyTo(result, 0);
        result[^1] = (byte)'\n';
        return result;
    }

    private LoadResult TooNew()
    {
        _readOnly = true;
        AppLog.Write(LogLevel.Error, LogCategory, "Save was written by a newer version; files left untouched.");
        return new LoadResult(null, LoadStatus.TooNew, NoticeTooNew);
    }

    private void CommitPrimary(Candidate save, string savePath, string bakPath)
    {
        byte[] current = save.Bytes!;
        if (save.Migrated)
        {
            string versionBak = Path.Combine(DirOf(savePath), "save.v" + save.OriginalVersion.ToString(CultureInfo.InvariantCulture) + ".bak.json");
            if (!AtomicFile.Write(versionBak, save.Bytes!, _mover, MoveRetries, _retryMs))
            {
                AppLog.Write(LogLevel.Warn, LogCategory, "Could not keep the pre-migration save copy.");
            }

            current = Serialize(save.Tree!);
            if (!AtomicFile.Write(savePath, current, _mover, MoveRetries, _retryMs))
            {
                AppLog.Write(LogLevel.Warn, LogCategory, "Migrated save could not be written yet; will retry on next save.");
            }
        }

        if (!AtomicFile.Write(bakPath, current, _mover, MoveRetries, _retryMs))
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Backup refresh failed.");
        }
    }

    private void PreserveCorrupt(string path, string prefix)
    {
        string stamp = DateTimeOffset.FromUnixTimeMilliseconds(_clock.WallMs()).UtcDateTime
            .ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string dir = DirOf(path);
        string target = Path.Combine(dir, prefix + stamp + ".json");
        for (int n = 2; File.Exists(target); n++)
        {
            target = Path.Combine(dir, prefix + stamp + "-" + n.ToString(CultureInfo.InvariantCulture) + ".json");
        }

        try
        {
            _mover.Move(path, target);
            AppLog.Write(LogLevel.Warn, LogCategory, "Corrupt save file preserved as " + Path.GetFileName(target) + ".");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write(LogLevel.Error, LogCategory, "Could not preserve corrupt save file: " + ex.GetType().Name + ".");
        }
    }

    private Candidate Inspect(string path)
    {
        if (!File.Exists(path))
        {
            return Candidate.Missing;
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Candidate.Invalid;
        }

        JsonObject? tree;
        try
        {
            ReadOnlySpan<byte> span = bytes;
            if (span.StartsWith(Encoding.UTF8.Preamble))
            {
                span = span.Slice(3);
            }

            tree = JsonNode.Parse(span) as JsonObject;
        }
        catch (JsonException)
        {
            return Candidate.Invalid;
        }

        if (tree is null)
        {
            return Candidate.Invalid;
        }

        int version = SaveMigrations.VersionOf(tree);
        if (version > SaveMigrations.CurrentVersion)
        {
            return new Candidate(true, false, true, null, null, bytes, version, false);
        }

        if (version < 0)
        {
            return Candidate.Invalid;
        }

        bool migrated = version < SaveMigrations.CurrentVersion;
        try
        {
            if (migrated)
            {
                tree = SaveMigrations.Migrate(tree, _defaults);
            }

            FillCwdKeys(tree);
            IReadOnlyList<DataIssue> issues = SchemaValidator.Validate(DataFiles.Save, tree);
            if (issues.Count > 0)
            {
                return Candidate.Invalid;
            }

            Tolerate(tree);
            SaveModel? model = tree.Deserialize<SaveModel>(SaveJson.Options);
            return model is null ? Candidate.Invalid : new Candidate(true, true, false, tree, model, bytes, version, migrated);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException or FormatException)
        {
            return Candidate.Invalid;
        }
    }

    // cwd_key is optional on disk but not in the model: without this a missing key is written back as null, and the next
    // start rejects the whole save. Saves already written that way are accepted again (F14).
    private static void FillCwdKeys(JsonObject tree)
    {
        if (tree["session_links"] is not JsonObject links)
        {
            return;
        }

        foreach (KeyValuePair<string, JsonNode?> pair in links)
        {
            if (pair.Value is JsonObject link && link["cwd_key"] is null)
            {
                link["cwd_key"] = string.Empty;
            }
        }
    }

    // One odd UI setting must not turn the whole save into a corrupt one (F14).
    private static void Tolerate(JsonObject tree)
    {
        if (tree["settings"] is not JsonObject settings)
        {
            return;
        }

        if (settings["band_pos"] is JsonObject pos
            && !(pos["screen_name"] is JsonValue name && name.TryGetValue(out string? _)
                 && pos["bottom"] is JsonValue bottom && bottom.TryGetValue(out int _)))
        {
            settings["band_pos"] = null;
        }

        if (settings["label_source"] is JsonValue label && label.TryGetValue(out string? source) && source == "session_name")
        {
            settings["label_source"] = "title";
        }
    }

    private static string DirOf(string path) => Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";

    private sealed record Candidate(bool Exists, bool Valid, bool TooNew, JsonObject? Tree, SaveModel? Model, byte[]? Bytes,
                                    int OriginalVersion, bool Migrated)
    {
        public static Candidate Missing { get; } = new(false, false, false, null, null, null, -1, false);

        public static Candidate Invalid { get; } = new(true, false, false, null, null, null, -1, false);
    }
}
