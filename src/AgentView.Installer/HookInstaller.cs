using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Core.Io;
using AgentView.Core.Logging;
using AgentView.Core.Time;
using AgentView.Save;

namespace AgentView.Installer;

/// <summary>
/// Hook install, removal and status (F16, R11). settings.json is edited as a JsonNode tree and written back with the shared
/// JsonTextFormatter and AtomicFile, keeping every byte outside the app's own entries (key order, indent, newline, BOM,
/// unescaped non-ASCII, number text). Runs on the UI thread.
/// </summary>
public sealed class HookInstaller
{
    /// <summary>App ownership marker value in every hook command.</summary>
    public const string Marker = "agentview-v1";

    /// <summary>Hook exe file name.</summary>
    public const string HookExeName = "agentview-hook.exe";

    /// <summary>Environment variable naming the dev build output folder of the hook exe (F16 dev run).</summary>
    public const string DevHookDirVariable = "AGENTVIEW_HOOK_DIR";

    /// <summary>Session id used by SelfTest (ignored by hook_mapping.ignored_session_ids).</summary>
    public const string SelfTestSessionId = "selftest";

    /// <summary>Event name used by SelfTest.</summary>
    public const string SelfTestEvent = "AgentviewSelfTest";

    /// <summary>Backup file suffix next to settings.json.</summary>
    public const string BackupSuffix = ".agentview.bak";

    /// <summary>install_state.json file name under Paths.AppDataDir.</summary>
    public const string InstallStateFileName = "install_state.json";

    private const string MarkerArgument = "--av-hook " + Marker;
    private const string LogCategory = "Ingest";
    private const int MaxWriteAttempts = 3;
    private const int HookTimeoutSec = 10;

    private static readonly HookGroup[] Groups =
    {
        new("PermissionRequest", null),
        new("PostToolUse", null),
        new("PostToolUseFailure", null),
        new("Stop", null),
        new("SessionEnd", null),
        new("SubagentStart", null),
        new("SubagentStop", null),
        new("Notification", "idle_prompt"),
    };

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly IClockSource _clock;
    private readonly Func<Paths, RunMode, string> _hookExe;
    private readonly IFileMover _mover;
    private bool? _lastSelfTestOk;
    private CachedRead? _cache;

    /// <summary>Creates the installer; clock supplies installed_at_ms (R6).</summary>
    public HookInstaller(IClockSource clock)
        : this(clock, DefaultHookExe, new FileMover())
    {
    }

    /// <summary>Test seam: custom hook exe resolver and file mover.</summary>
    internal HookInstaller(IClockSource clock, Func<Paths, RunMode, string> hookExe, IFileMover mover)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(hookExe);
        ArgumentNullException.ThrowIfNull(mover);
        _clock = clock;
        _hookExe = hookExe;
        _mover = mover;
    }

    /// <summary>The eight app hook events, in install order.</summary>
    public static IReadOnlyList<string> Events { get; } = Groups.Select(g => g.Event).ToArray();

    /// <summary>Test hook: runs after the new text is built and before the mtime re-check (attempt number 1..3).</summary>
    internal Action<int>? BeforeWriteCheck { get; set; }

    /// <summary>
    /// The single producer of hook command strings: "&lt;exe with forward slashes&gt;" --av-hook agentview-v1 --event ev
    /// [--kind kind]. The exe path comes from the run mode and is never a build output constant (F16 #14).
    /// </summary>
    public static string BuildCommand(Paths paths, RunMode mode, string ev, string? kind) =>
        FormatCommand(DefaultHookExe(paths, mode), ev, kind);

    /// <summary>
    /// R11 checks in order: settings readable, not disableAllHooks, eight marked groups, exe path current and present,
    /// events dir writable, last self test not failed. settings.json is reparsed only when its mtime or length changes.
    /// </summary>
    public HookStatus CheckStatus(Paths paths, RunMode mode)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ReadResult read = ReadSettingsCached(paths.ClaudeSettings);
        if (read.Outcome == ReadOutcome.Missing)
        {
            return HookStatus.NotInstalled;
        }

        if (read.Outcome != ReadOutcome.Ok || read.File is null)
        {
            return HookStatus.SettingsUnreadable;
        }

        JsonObject root = read.File.Root;
        if (root["disableAllHooks"] is JsonValue disabled && disabled.GetValueKind() == JsonValueKind.True)
        {
            return HookStatus.Disabled;
        }

        List<string> marked = MarkedCommands(root);
        int present = Groups.Count(g => HasGroup(root, g));
        if (present == 0)
        {
            return HookStatus.NotInstalled;
        }

        if (present < Groups.Length)
        {
            return HookStatus.Partial;
        }

        InstallState? state = ReadInstallState(paths);
        if (state is null)
        {
            return HookStatus.NotInstalled;
        }

        string currentExe = NormalizeExe(_hookExe(paths, mode));
        bool pathChanged = !SamePath(state.HookCmdPath, currentExe)
                           || marked.Any(c => !SamePath(ExeOf(c), currentExe));
        if (pathChanged || !File.Exists(currentExe))
        {
            return HookStatus.ExeMissing;
        }

        if (!EventsDirWritable(paths.EventsDir))
        {
            return HookStatus.EventsDirUnwritable;
        }

        return _lastSelfTestOk == false ? HookStatus.SelftestFailed : HookStatus.Ok;
    }

    /// <summary>
    /// Merges the eight groups (after removing every marked entry) into settings.json, writes the backup once on the success
    /// path and records install_state.json. A file with comments, duplicate keys or non-JSON text is left untouched.
    /// </summary>
    public InstallResult Install(Paths paths, RunMode mode)
    {
        ArgumentNullException.ThrowIfNull(paths);
        string exe = NormalizeExe(_hookExe(paths, mode));
        InstallResult result = Edit(paths.ClaudeSettings, createIfMissing: true, root =>
        {
            RemoveMarked(root);
            if (!root.TryGetPropertyValue("hooks", out JsonNode? hooksNode) || hooksNode is null)
            {
                hooksNode = new JsonObject();
                root["hooks"] = hooksNode;
            }

            if (hooksNode is not JsonObject hooks)
            {
                return EditOutcome.Fail("install.hooks_not_object");
            }

            foreach (HookGroup group in Groups)
            {
                if (!hooks.TryGetPropertyValue(group.Event, out JsonNode? listNode) || listNode is null)
                {
                    listNode = new JsonArray();
                    hooks[group.Event] = listNode;
                }

                if (listNode is not JsonArray list)
                {
                    return EditOutcome.Fail("install.hooks_not_object");
                }

                list.Add(GroupNode(group, FormatCommand(exe, group.Event, group.Kind)));
            }

            return EditOutcome.Changed;
        });

        if (!result.Ok)
        {
            return result;
        }

        var state = new InstallState(Marker, exe, Events, _clock.WallMs());
        if (!WriteInstallState(paths, state))
        {
            return result with { Ok = false, ReasonKey = "install.state_write_failed" };
        }

        AppLog.Write(LogLevel.Info, LogCategory, "Hooks installed (" + Groups.Length + " groups).");
        return result;
    }

    /// <summary>Removes only marked entries (and an emptied hooks key), then deletes install_state.json.</summary>
    public InstallResult Uninstall(Paths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        InstallResult result = Edit(paths.ClaudeSettings, createIfMissing: false, root =>
        {
            bool hooksEmptied = RemoveMarked(root);
            if (hooksEmptied)
            {
                root.Remove("hooks");
            }

            return WasChanged ? EditOutcome.Changed : EditOutcome.Unchanged;
        });

        if (!result.Ok && result.ReasonKey != "install.settings_missing")
        {
            return result;
        }

        try
        {
            string statePath = InstallStatePath(paths);
            if (File.Exists(statePath))
            {
                File.Delete(statePath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new InstallResult(false, "install.state_write_failed", result.BackupPath);
        }

        AppLog.Write(LogLevel.Info, LogCategory, "Hooks removed.");
        return new InstallResult(true, null, result.BackupPath);
    }

    /// <summary>
    /// Runs the hook exe with synthetic stdin (sid "selftest") and returns true when a matching line was appended to an
    /// event file before timeout. LOCALAPPDATA of the child is derived from paths so tests stay in their temp folder.
    /// </summary>
    public bool SelfTest(Paths paths, RunMode mode, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(paths);
        bool ok = RunSelfTest(paths, mode, timeout);
        _lastSelfTestOk = ok;
        AppLog.Write(ok ? LogLevel.Info : LogLevel.Warn, LogCategory, "Hook self test " + (ok ? "passed." : "failed."));
        return ok;
    }

    /// <summary>Default resolver: Release = &lt;app folder&gt;/hook/agentview-hook.exe; Dev = AGENTVIEW_HOOK_DIR, else the same as Release.</summary>
    internal static string DefaultHookExe(Paths paths, RunMode mode)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (mode == RunMode.Dev)
        {
            string? devDir = Environment.GetEnvironmentVariable(DevHookDirVariable);
            if (!string.IsNullOrWhiteSpace(devDir))
            {
                return Path.Combine(devDir, HookExeName);
            }
        }

        return Path.Combine(AppContext.BaseDirectory, "hook", HookExeName);
    }

    /// <summary>Formats one command from an exe path (the only place the command text is assembled).</summary>
    internal static string FormatCommand(string exePath, string ev, string? kind)
    {
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        ArgumentException.ThrowIfNullOrEmpty(ev);
        string command = "\"" + NormalizeExe(exePath) + "\" " + MarkerArgument + " --event " + ev;
        return kind is null ? command : command + " --kind " + kind;
    }

    internal static string InstallStatePath(Paths paths) => Path.Combine(paths.AppDataDir, InstallStateFileName);

    internal static InstallState? ReadInstallState(Paths paths)
    {
        try
        {
            string path = InstallStatePath(paths);
            if (!File.Exists(path))
            {
                return null;
            }

            using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("marker", out JsonElement marker) || marker.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("hook_cmd_path", out JsonElement cmd) || cmd.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("events", out JsonElement events) || events.ValueKind != JsonValueKind.Array
                || !root.TryGetProperty("installed_at_ms", out JsonElement at) || !at.TryGetInt64(out long installedAt))
            {
                return null;
            }

            var names = events.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray();
            return new InstallState(marker.GetString()!, cmd.GetString()!, names, installedAt);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    // Set by RemoveMarked within one Edit pass so Uninstall can tell "nothing to remove" from "removed".
    private bool WasChanged { get; set; }

    private static string NormalizeExe(string exePath) => exePath.Replace('\\', '/');

    private static bool SamePath(string? a, string? b) =>
        a is not null && b is not null && string.Equals(NormalizeExe(a), NormalizeExe(b), StringComparison.OrdinalIgnoreCase);

    private static bool IsMarked(string command) => command.Contains(MarkerArgument, StringComparison.Ordinal);

    private static string? ExeOf(string command)
    {
        if (!command.StartsWith('"'))
        {
            return null;
        }

        int end = command.IndexOf('"', 1);
        return end < 0 ? null : command.Substring(1, end - 1);
    }

    private static JsonObject GroupNode(HookGroup group, string command)
    {
        var node = new JsonObject();
        if (group.Kind is not null)
        {
            node["matcher"] = group.Kind;
        }

        node["hooks"] = new JsonArray(new JsonObject
        {
            ["type"] = "command",
            ["command"] = command,
            ["async"] = true,
            ["timeout"] = HookTimeoutSec,
        });
        return node;
    }

    private static IEnumerable<JsonObject> HookObjects(JsonArray groups)
    {
        foreach (JsonNode? group in groups)
        {
            if (group is JsonObject g && g["hooks"] is JsonArray list)
            {
                foreach (JsonNode? hook in list)
                {
                    if (hook is JsonObject h)
                    {
                        yield return h;
                    }
                }
            }
        }
    }

    private static string? CommandOf(JsonObject hook) =>
        hook["command"] is JsonValue value && value.TryGetValue(out string? command) ? command : null;

    private static List<string> MarkedCommands(JsonObject root)
    {
        var result = new List<string>();
        if (root["hooks"] is not JsonObject hooks)
        {
            return result;
        }

        foreach (KeyValuePair<string, JsonNode?> pair in hooks)
        {
            if (pair.Value is JsonArray groups)
            {
                result.AddRange(HookObjects(groups).Select(CommandOf).Where(c => c is not null && IsMarked(c)).Select(c => c!));
            }
        }

        return result;
    }

    private static bool HasGroup(JsonObject root, HookGroup group)
    {
        if (root["hooks"] is not JsonObject hooks || hooks[group.Event] is not JsonArray groups)
        {
            return false;
        }

        string eventArg = " --event " + group.Event;
        foreach (JsonNode? node in groups)
        {
            if (node is not JsonObject g || g["hooks"] is not JsonArray list)
            {
                continue;
            }

            string? matcher = g["matcher"] is JsonValue m && m.TryGetValue(out string? text) ? text : null;
            if (group.Kind is not null && matcher != group.Kind)
            {
                continue;
            }

            foreach (JsonNode? hook in list)
            {
                string? command = hook is JsonObject h ? CommandOf(h) : null;
                if (command is not null && IsMarked(command)
                    && (command.EndsWith(eventArg, StringComparison.Ordinal) || command.Contains(eventArg + " ", StringComparison.Ordinal)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool EventsDirWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            string probe = Path.Combine(dir, ".write-probe-" + Guid.NewGuid().ToString("N"));
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static ReadResult ReadSettings(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new ReadResult(ReadOutcome.Missing, null);
            }

            long mtime = ToNs(File.GetLastWriteTimeUtc(path));
            byte[] raw = File.ReadAllBytes(path);
            bool bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            string text = StrictUtf8.GetString(raw, bom ? 3 : 0, raw.Length - (bom ? 3 : 0));
            if (HasDuplicateKeys(text))
            {
                return new ReadResult(ReadOutcome.DuplicateKey, null);
            }

            if (JsonNode.Parse(text) is not JsonObject root)
            {
                return new ReadResult(ReadOutcome.Invalid, null);
            }

            string body = text.TrimEnd('\r', '\n');
            string newline = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : body.Contains('\n') ? "\n" : string.Empty;
            string trailing = text.EndsWith("\r\n", StringComparison.Ordinal) ? "\r\n" : text.EndsWith('\n') ? "\n" : string.Empty;
            // Single-line files stay compact: no newline and no indent unit.
            string indent = newline.Length == 0 ? string.Empty : DetectIndent(body);
            return new ReadResult(ReadOutcome.Ok, new SettingsFile(raw, root, bom, newline, indent, trailing, mtime));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ReadResult(ReadOutcome.Unreadable, null);
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException or ArgumentException or InvalidOperationException)
        {
            return new ReadResult(ReadOutcome.Invalid, null);
        }
    }

    private static bool HasDuplicateKeys(string text)
    {
        // .NET 8 JsonObject throws lazily on duplicate keys (M19); checking up front keeps the outcome deterministic (TA16-7).
        using JsonDocument doc = JsonDocument.Parse(text);
        return HasDuplicateKeys(doc.RootElement);
    }

    private static bool HasDuplicateKeys(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (!names.Add(property.Name) || HasDuplicateKeys(property.Value))
                    {
                        return true;
                    }
                }

                return false;
            case JsonValueKind.Array:
                return element.EnumerateArray().Any(HasDuplicateKeys);
            default:
                return false;
        }
    }

    private static string DetectIndent(string body)
    {
        foreach (string line in body.Split('\n').Skip(1))
        {
            string trimmed = line.TrimEnd('\r');
            if (trimmed.Length == 0 || trimmed.Trim().Length == 0)
            {
                continue;
            }

            if (trimmed[0] == '\t')
            {
                return "\t";
            }

            int spaces = trimmed.Length - trimmed.TrimStart(' ').Length;
            if (spaces > 0)
            {
                return new string(' ', spaces);
            }
        }

        return "  ";
    }

    private static long ToNs(DateTime utc) => (utc - DateTime.UnixEpoch).Ticks * 100;

    private static long? MtimeNs(string path) => File.Exists(path) ? ToNs(File.GetLastWriteTimeUtc(path)) : null;

    private ReadResult ReadSettingsCached(string path)
    {
        long? mtime = MtimeNs(path);
        long length = mtime is null ? -1 : new FileInfo(path).Length;
        if (_cache is not null && _cache.Path == path && _cache.MtimeNs == mtime && _cache.Length == length)
        {
            return _cache.Result;
        }

        ReadResult result = ReadSettings(path);
        _cache = new CachedRead(path, mtime, length, result);
        return result;
    }

    /// <summary>Returns true when the hooks object was emptied by this removal.</summary>
    private bool RemoveMarked(JsonObject root)
    {
        if (root["hooks"] is not JsonObject hooks)
        {
            return false;
        }

        bool changed = false;
        foreach (string ev in hooks.Select(p => p.Key).ToList())
        {
            if (hooks[ev] is not JsonArray groups)
            {
                continue;
            }

            bool groupsChanged = false;
            for (int i = groups.Count - 1; i >= 0; i--)
            {
                if (groups[i] is not JsonObject g || g["hooks"] is not JsonArray list)
                {
                    continue;
                }

                bool removed = false;
                for (int j = list.Count - 1; j >= 0; j--)
                {
                    if (list[j] is JsonObject h && CommandOf(h) is string command && IsMarked(command))
                    {
                        list.RemoveAt(j);
                        removed = true;
                    }
                }

                if (removed)
                {
                    groupsChanged = true;
                    if (list.Count == 0)
                    {
                        groups.RemoveAt(i);
                    }
                }
            }

            if (groupsChanged)
            {
                changed = true;
                if (groups.Count == 0)
                {
                    hooks.Remove(ev);
                }
            }
        }

        WasChanged |= changed;
        return changed && hooks.Count == 0;
    }

    private InstallResult Edit(string settingsPath, bool createIfMissing, Func<JsonObject, EditOutcome> change)
    {
        for (int attempt = 1; attempt <= MaxWriteAttempts; attempt++)
        {
            WasChanged = false;
            ReadResult read = ReadSettings(settingsPath);
            SettingsFile file;
            switch (read.Outcome)
            {
                case ReadOutcome.Ok when read.File is not null:
                    file = read.File;
                    break;
                case ReadOutcome.Missing when createIfMissing:
                    file = new SettingsFile(Array.Empty<byte>(), new JsonObject(), false, "\n", "  ", "\n", null);
                    break;
                case ReadOutcome.Missing:
                    return new InstallResult(false, "install.settings_missing", null);
                case ReadOutcome.DuplicateKey:
                    return new InstallResult(false, "install.settings_duplicate_key", null);
                case ReadOutcome.Unreadable:
                    return new InstallResult(false, "install.settings_unreadable", null);
                default:
                    return new InstallResult(false, "install.settings_not_json", null);
            }

            EditOutcome outcome = change(file.Root);
            if (outcome.ReasonKey is not null)
            {
                return new InstallResult(false, outcome.ReasonKey, null);
            }

            if (!outcome.HasChanges)
            {
                return new InstallResult(true, null, null);
            }

            byte[] text = JsonTextFormatter.Format(file.Root, file.Indent, file.Newline, file.Bom);
            byte[] content = new byte[text.Length + Encoding.UTF8.GetByteCount(file.TrailingNewline)];
            text.CopyTo(content, 0);
            Encoding.UTF8.GetBytes(file.TrailingNewline, 0, file.TrailingNewline.Length, content, text.Length);

            BeforeWriteCheck?.Invoke(attempt);
            if (MtimeNs(settingsPath) != file.MtimeNs)
            {
                // Someone (Claude Code, the user) wrote the file after we read it: start over (F16 step 5).
                continue;
            }

            string? backupPath = null;
            if (file.MtimeNs is not null)
            {
                backupPath = settingsPath + BackupSuffix;
                if (!AtomicFile.Write(backupPath, file.Raw, _mover))
                {
                    return new InstallResult(false, "install.backup_failed", null);
                }
            }

            if (!AtomicFile.Write(settingsPath, content, _mover))
            {
                return new InstallResult(false, "install.write_failed", backupPath);
            }

            return new InstallResult(true, null, backupPath);
        }

        return new InstallResult(false, "install.settings_changed", null);
    }

    private bool WriteInstallState(Paths paths, InstallState state)
    {
        var events = new JsonArray();
        foreach (string ev in state.Events)
        {
            events.Add(ev);
        }

        var node = new JsonObject
        {
            ["marker"] = state.Marker,
            ["hook_cmd_path"] = state.HookCmdPath,
            ["events"] = events,
            ["installed_at_ms"] = state.InstalledAtMs,
        };
        return AtomicFile.Write(InstallStatePath(paths), JsonTextFormatter.Format(node, "  ", "\n", bom: false), _mover);
    }

    private bool RunSelfTest(Paths paths, RunMode mode, TimeSpan timeout)
    {
        string exe = _hookExe(paths, mode);
        if (!File.Exists(exe))
        {
            return false;
        }

        Dictionary<string, long> before = EventFileSizes(paths.EventsDir);
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("--av-hook");
        start.ArgumentList.Add(Marker);
        start.ArgumentList.Add("--event");
        start.ArgumentList.Add(SelfTestEvent);
        string? localAppData = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(paths.LocalAppDataDir));
        if (localAppData is not null)
        {
            start.Environment["LOCALAPPDATA"] = localAppData;
        }

        try
        {
            using Process? process = Process.Start(start);
            if (process is null)
            {
                return false;
            }

            byte[] input = Encoding.UTF8.GetBytes("{\"hook_event_name\":\"" + SelfTestEvent + "\",\"session_id\":\"" + SelfTestSessionId + "\"}");
            process.StandardInput.BaseStream.Write(input, 0, input.Length);
            process.StandardInput.Close();
            if (!process.WaitForExit(timeout))
            {
                try
                {
                    process.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                {
                    // Already gone.
                }

                return false;
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            return false;
        }

        return HasSelfTestLine(paths.EventsDir, before);
    }

    private static Dictionary<string, long> EventFileSizes(string dir)
    {
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(dir))
        {
            return sizes;
        }

        foreach (string path in Directory.EnumerateFiles(dir, "events-*.jsonl"))
        {
            sizes[path] = new FileInfo(path).Length;
        }

        return sizes;
    }

    private static bool HasSelfTestLine(string dir, Dictionary<string, long> before)
    {
        foreach (KeyValuePair<string, long> pair in EventFileSizes(dir))
        {
            long from = before.TryGetValue(pair.Key, out long size) ? size : 0;
            if (pair.Value <= from)
            {
                continue;
            }

            byte[] added;
            using (var stream = new FileStream(pair.Key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                stream.Seek(from, SeekOrigin.Begin);
                added = new byte[pair.Value - from];
                stream.ReadExactly(added);
            }

            foreach (string line in Encoding.UTF8.GetString(added).Split('\n'))
            {
                if (IsSelfTestLine(line))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsSelfTestLine(string line)
    {
        if (line.Trim().Length == 0)
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            return root.ValueKind == JsonValueKind.Object
                   && root.TryGetProperty("sid", out JsonElement sid) && sid.ValueKind == JsonValueKind.String && sid.GetString() == SelfTestSessionId
                   && root.TryGetProperty("ev", out JsonElement ev) && ev.ValueKind == JsonValueKind.String && ev.GetString() == SelfTestEvent;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private enum ReadOutcome
    {
        Ok,
        Missing,
        Unreadable,
        Invalid,
        DuplicateKey,
    }

    private sealed record HookGroup(string Event, string? Kind);

    private sealed record SettingsFile(byte[] Raw, JsonObject Root, bool Bom, string Newline, string Indent, string TrailingNewline, long? MtimeNs);

    private sealed record ReadResult(ReadOutcome Outcome, SettingsFile? File);

    private sealed record CachedRead(string Path, long? MtimeNs, long Length, ReadResult Result);

    private sealed record EditOutcome(bool HasChanges, string? ReasonKey)
    {
        public static EditOutcome Changed { get; } = new(true, null);

        public static EditOutcome Unchanged { get; } = new(false, null);

        public static EditOutcome Fail(string reasonKey) => new(false, reasonKey);
    }
}
