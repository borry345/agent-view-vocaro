using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AgentView.Core.Logging;
using AgentView.Core.Time;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// F11 chronicle: appends one JSON line per event to chronicle.jsonl (FileStream FileMode.Append, never deleted, rotated to
/// chronicle-YYYYMMDD-HHMMSS.jsonl past rotate_bytes) and queues the rendered sentence as a subtitle. Eligibility (R16) is the
/// caller's job; Record writes what it gets except exact duplicates of key "&lt;sid or char&gt;|&lt;type&gt;|&lt;ts&gt;" (crash replay, N5).
/// </summary>
public sealed class Chronicle
{
    /// <summary>Render-only parameter: session id used for the dedupe key, never written to params (R12).</summary>
    public const string ParamSid = "sid";

    /// <summary>Render-only parameter: new display name for the rename template, never written to params.</summary>
    public const string ParamName = "name";

    /// <summary>Render-only parameter: overrides the {char} text (e.g. the old name on rename), never written to params.</summary>
    public const string ParamCharName = "char_name";

    private const string ParamChar = "char";
    private const string ParamFurniture = "furniture";

    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly GameData _data;
    private readonly SaveModel _save;
    private readonly string _filePath;
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    private readonly Queue<string> _keyOrder = new();

    /// <summary>Creates the chronicle writing to filePath (Engine passes Paths.ChroniclePath) and loads the dedupe keys of the
    /// last dedupe_tail_lines lines of the current file. Read failures are logged and start with an empty key set.</summary>
    public Chronicle(GameData data, SaveModel save, string filePath)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        _filePath = filePath;
        Subtitles = new SubtitleQueue(data.Chronicle.Subtitle, data.Strings);
        LoadTailKeys();
        EnsureTrailingNewline();
    }

    /// <summary>Subtitle queue fed by every recorded event.</summary>
    public SubtitleQueue Subtitles { get; }

    /// <summary>
    /// Writes one event line {"v":1,"ts","day","type","char","params","text","key"} and queues its subtitle. parameters may hold
    /// numbers, character ids and furniture ids (R12: no cwd, folder names or session text); "sid", "name" and "char_name" are
    /// render/key only and are not written. A key already seen is ignored (no line, no subtitle). I/O failures are logged.
    /// </summary>
    public void Record(ChronicleType type, long ts, string? charId, IReadOnlyDictionary<string, object> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        string typeName = TypeName(type);
        string? sid = parameters.TryGetValue(ParamSid, out object? s) ? s as string : null;
        string key = (sid ?? charId ?? "-") + "|" + typeName + "|" + ts.ToString(CultureInfo.InvariantCulture);
        if (_keys.Contains(key))
        {
            return;
        }

        string text = Render(typeName, charId, parameters);
        byte[] line = BuildLine(ts, typeName, charId, parameters, text, key);
        Append(line, ts);
        RememberKey(key);
        Subtitles.Enqueue(text);
    }

    /// <summary>Game day of ts for chronicle lines: floor((ts - first_run_ms) / day) + 1, never below 1 (R6).</summary>
    public long DayOf(long ts)
    {
        long dayMs = Math.Max(1, _data.Timing.GameDayHours) * 3_600_000L;
        return (Clocks.Elapsed(ts, _save.FirstRunMs) / dayMs) + 1;
    }

    /// <summary>Snake_case type name used in lines and template lookups.</summary>
    public static string TypeName(ChronicleType type) => type switch
    {
        ChronicleType.Join => "join",
        ChronicleType.Recruit => "recruit",
        ChronicleType.DormUpgrade => "dorm_upgrade",
        ChronicleType.FurnitureBuy => "furniture_buy",
        ChronicleType.AffectionStageUp => "affection_stage_up",
        ChronicleType.SessionStart => "session_start",
        ChronicleType.SessionEnd => "session_end",
        ChronicleType.FirstWait => "first_wait",
        ChronicleType.AbsenceSummary => "absence_summary",
        ChronicleType.Rename => "rename",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown chronicle type."),
    };

    // Template: chronicle.json templates[type] -> strings key -> sentence with {placeholder} substitution.
    // {char} = char_name parameter or the character display name; {furniture} = furniture name string; others = parameter text.
    private string Render(string typeName, string? charId, IReadOnlyDictionary<string, object> parameters)
    {
        if (!_data.Chronicle.Templates.TryGetValue(typeName, out string? templateKey)
            || !_data.Strings.Strings.TryGetValue(templateKey, out string? template))
        {
            return typeName;
        }

        var builder = new StringBuilder(template.Length + 16);
        int i = 0;
        while (i < template.Length)
        {
            int open = template.IndexOf('{', i);
            int close = open < 0 ? -1 : template.IndexOf('}', open + 1);
            if (open < 0 || close < 0)
            {
                builder.Append(template, i, template.Length - i);
                break;
            }

            builder.Append(template, i, open - i);
            string name = template.Substring(open + 1, close - open - 1);
            builder.Append(Placeholder(name, charId, parameters) ?? template.Substring(open, close - open + 1));
            i = close + 1;
        }

        return builder.ToString();
    }

    private string? Placeholder(string name, string? charId, IReadOnlyDictionary<string, object> parameters)
    {
        if (name == ParamChar)
        {
            if (parameters.TryGetValue(ParamCharName, out object? overrideName) && overrideName is string text)
            {
                return text;
            }

            return charId is null ? null : DisplayName(charId);
        }

        if (!parameters.TryGetValue(name, out object? value))
        {
            return null;
        }

        if (name == ParamFurniture && value is string defId)
        {
            FurnitureDef? def = _data.Furniture.Furniture.FirstOrDefault(f => f.Id == defId);
            if (def is not null && _data.Strings.Strings.TryGetValue(def.NameKey, out string? furnitureName))
            {
                return furnitureName;
            }
        }

        return Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    private string DisplayName(string charId)
    {
        SaveRosterMember? member = _save.Roster.FirstOrDefault(m => m.CharId == charId);
        if (member?.DisplayName is { Length: > 0 } renamed)
        {
            return renamed;
        }

        CharacterDef? def = _data.Characters.Characters.FirstOrDefault(c => c.Id == charId);
        return def is not null && _data.Strings.Strings.TryGetValue(def.NameKey, out string? name) ? name : charId;
    }

    private byte[] BuildLine(long ts, string typeName, string? charId, IReadOnlyDictionary<string, object> parameters, string text, string key)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber("v", 1);
            writer.WriteNumber("ts", ts);
            writer.WriteNumber("day", DayOf(ts));
            writer.WriteString("type", typeName);
            if (charId is null)
            {
                writer.WriteNull("char");
            }
            else
            {
                writer.WriteString("char", charId);
            }

            writer.WriteStartObject("params");
            foreach (KeyValuePair<string, object> pair in parameters.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (pair.Key is ParamSid or ParamName or ParamCharName)
                {
                    continue;
                }

                WriteValue(writer, pair.Key, pair.Value);
            }

            writer.WriteEndObject();
            writer.WriteString("text", text);
            writer.WriteString("key", key);
            writer.WriteEndObject();
        }

        stream.WriteByte((byte)'\n');
        return stream.ToArray();
    }

    private static void WriteValue(Utf8JsonWriter writer, string name, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNull(name);
                break;
            case int i:
                writer.WriteNumber(name, i);
                break;
            case long l:
                writer.WriteNumber(name, l);
                break;
            case double d:
                writer.WriteNumber(name, d);
                break;
            case bool b:
                writer.WriteBoolean(name, b);
                break;
            default:
                writer.WriteString(name, Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
        }
    }

    private void Append(byte[] line, long ts)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var info = new FileInfo(_filePath);
            if (info.Exists && info.Length > 0 && info.Length + line.Length > _data.Chronicle.RotateBytes)
            {
                Rotate(ts);
            }

            using var stream = new FileStream(_filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            stream.Write(line, 0, line.Length);
        }
        catch (IOException ex)
        {
            AppLog.Write(LogLevel.Error, Economy.LogCategory, "Chronicle append failed: " + ex.GetType().Name);
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLog.Write(LogLevel.Error, Economy.LogCategory, "Chronicle append failed: " + ex.GetType().Name);
        }
    }

    // Rotation name uses the UTC time of the event being written (no clock read); a numeric suffix avoids collisions.
    private void Rotate(long ts)
    {
        string dir = Path.GetDirectoryName(_filePath) ?? string.Empty;
        string stem = Path.GetFileNameWithoutExtension(_filePath);
        string ext = Path.GetExtension(_filePath);
        string stamp = DateTimeOffset.FromUnixTimeMilliseconds(ts).UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string target = Path.Combine(dir, stem + "-" + stamp + ext);
        for (int n = 1; File.Exists(target); n++)
        {
            target = Path.Combine(dir, stem + "-" + stamp + "-" + n.ToString(CultureInfo.InvariantCulture) + ext);
        }

        File.Move(_filePath, target);
        AppLog.Write(LogLevel.Info, Economy.LogCategory, "Chronicle rotated.");
    }

    // A crash can leave the last line without its newline; the next append would then continue that torn line and become
    // unparsable (PM decision 30). Terminate it with one '\n' at open time; the torn text itself is left as it is.
    private void EnsureTrailingNewline()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return;
            }

            using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            if (stream.Length == 0)
            {
                return;
            }

            stream.Seek(-1, SeekOrigin.End);
            if (stream.ReadByte() == '\n')
            {
                return;
            }

            stream.Seek(0, SeekOrigin.End);
            stream.WriteByte((byte)'\n');
            AppLog.Write(LogLevel.Warn, Economy.LogCategory, "Chronicle ended without a newline; terminated the torn last line.");
        }
        catch (IOException ex)
        {
            AppLog.Write(LogLevel.Error, Economy.LogCategory, "Chronicle newline repair failed: " + ex.GetType().Name);
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLog.Write(LogLevel.Error, Economy.LogCategory, "Chronicle newline repair failed: " + ex.GetType().Name);
        }
    }

    private void LoadTailKeys()
    {
        int tail = Math.Max(0, _data.Chronicle.DedupeTailLines);
        try
        {
            if (!File.Exists(_filePath) || tail == 0)
            {
                return;
            }

            var lines = new Queue<string>();
            using (var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    lines.Enqueue(line);
                    if (lines.Count > tail)
                    {
                        lines.Dequeue();
                    }
                }
            }

            foreach (string line in lines)
            {
                string? key = KeyOf(line);
                if (key is not null)
                {
                    RememberKey(key);
                }
            }
        }
        catch (IOException ex)
        {
            AppLog.Write(LogLevel.Error, Economy.LogCategory, "Chronicle tail read failed: " + ex.GetType().Name);
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLog.Write(LogLevel.Error, Economy.LogCategory, "Chronicle tail read failed: " + ex.GetType().Name);
        }
    }

    private static string? KeyOf(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("key", out JsonElement key)
                   && key.ValueKind == JsonValueKind.String
                ? key.GetString()
                : null;
        }
        catch (JsonException)
        {
            // A torn last line after a crash is skipped.
            return null;
        }
    }

    private void RememberKey(string key)
    {
        if (!_keys.Add(key))
        {
            return;
        }

        _keyOrder.Enqueue(key);
        int tail = Math.Max(1, _data.Chronicle.DedupeTailLines);
        while (_keyOrder.Count > tail)
        {
            _keys.Remove(_keyOrder.Dequeue());
        }
    }
}
