using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Core.Io;
using AgentView.Core.Time;
using AgentView.TestKit;

// The hook dev variable and the static AppLog are process wide; scenarios run one at a time.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace AgentView.Integration.Tests;

/// <summary>
/// A fake user home in a temp directory: APPDATA, LOCALAPPDATA and USERPROFILE all point below it, and Paths is resolved from
/// those values only (never the real environment). Writes hook event lines (R10) and transcript records the way the hook exe
/// and Claude Code would, and reads the chronicle back.
/// </summary>
internal sealed class Home : IDisposable
{
    /// <summary>Folder of every synthetic session (only its label shows up in the app).</summary>
    public const string Cwd = @"C:\work\demo";

    private const string Slug = "C--work-demo";

    private readonly TempDirectory _temp = new();
    private readonly Dictionary<string, string> _env;

    /// <summary>Creates the home; T0 is the wall time at creation, rounded down to a whole second.</summary>
    public Home()
    {
        _env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["APPDATA"] = _temp.Combine("roaming"),
            ["LOCALAPPDATA"] = _temp.Combine("local"),
            ["USERPROFILE"] = _temp.Combine("home"),
        };
        Paths = Paths.Resolve(name => _env.TryGetValue(name, out string? value) ? value : null);

        // Real wall time keeps file mtimes and record times in the same range (transcript active window, seen-id window).
        long wall = new SystemClock().WallMs();
        T0 = wall - (wall % 1_000);
    }

    /// <summary>Paths of the fake home.</summary>
    public Paths Paths { get; }

    /// <summary>Scenario start time (epoch ms).</summary>
    public long T0 { get; }

    /// <summary>Fake LOCALAPPDATA (child processes get this value).</summary>
    public string LocalAppData => _env["LOCALAPPDATA"];

    /// <summary>Appends one R10 line to events-YYYY-MM-DD.jsonl (UTC date of ts, like the hook) with every key present.</summary>
    public void AppendEvent(string ev, string sid, long ts, string? cwd = Cwd, string? tool = null)
    {
        var record = new JsonObject
        {
            ["v"] = 1,
            ["ts"] = ts,
            ["ev"] = ev,
            ["sid"] = sid,
            ["aid"] = null,
            ["tool"] = tool,
            ["cwd"] = cwd,
            ["pm"] = null,
            ["kind"] = null,
        };
        string name = "events-" + DateTimeOffset.FromUnixTimeMilliseconds(ts).UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".jsonl";
        AppendLine(Path.Combine(Paths.EventsDir, name), record.ToJsonString());
    }

    /// <summary>Appends one assistant record with usage (input = tokens, other keys 0) to projects/&lt;slug&gt;/&lt;sid&gt;.jsonl.</summary>
    public void AppendAssistant(string sid, string messageId, long ts, long tokens)
    {
        var record = new JsonObject
        {
            ["type"] = "assistant",
            ["sessionId"] = sid,
            ["cwd"] = Cwd,
            ["entrypoint"] = "cli",
            ["isSidechain"] = false,
            ["timestamp"] = DateTimeOffset.FromUnixTimeMilliseconds(ts).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["message"] = new JsonObject
            {
                ["id"] = messageId,
                ["role"] = "assistant",
                ["content"] = new JsonArray(),
                ["stop_reason"] = "tool_use",
                ["usage"] = new JsonObject
                {
                    ["input_tokens"] = tokens,
                    ["output_tokens"] = 0,
                    ["cache_creation_input_tokens"] = 0,
                    ["cache_read_input_tokens"] = 0,
                },
            },
        };
        AppendLine(Path.Combine(Paths.ProjectsDir, Slug, sid + ".jsonl"), record.ToJsonString());
    }

    /// <summary>Chronicle lines (type, ts) in file order; empty when the file does not exist yet.</summary>
    public List<(string Type, long Ts)> Chronicle()
    {
        if (!File.Exists(Paths.ChroniclePath))
        {
            return new List<(string, long)>();
        }

        return File.ReadAllLines(Paths.ChroniclePath, Encoding.UTF8)
            .Where(l => l.Length > 0)
            .Select(l =>
            {
                using JsonDocument doc = JsonDocument.Parse(l);
                return (doc.RootElement.GetProperty("type").GetString()!, doc.RootElement.GetProperty("ts").GetInt64());
            })
            .ToList();
    }

    /// <summary>Chronicle types only.</summary>
    public List<string> ChronicleTypes() => Chronicle().Select(c => c.Type).ToList();

    /// <summary>Deletes the temp tree.</summary>
    public void Dispose() => _temp.Dispose();

    private static void AppendLine(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        byte[] bytes = Encoding.UTF8.GetBytes(json + "\n");
        using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        stream.Write(bytes, 0, bytes.Length);
    }
}
