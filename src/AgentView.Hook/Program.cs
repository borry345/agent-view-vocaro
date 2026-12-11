using System;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace AgentView.Hook;

/// <summary>
/// Hook writer entry (TECH_SPEC 5.1, R10, R12). Always exits 0 with no stdout and swallows every exception so a Claude Code
/// session is never blocked. Only R10 fields are copied to the event file; tool_input, reason, paths and the rest are dropped.
/// For a permission request one summary line of tool_input (R22), or the words of a question, goes to the app over a pipe
/// and nowhere else.
/// </summary>
internal static class Program
{
    /// <summary>A written line including its newline must stay below this many bytes (single WriteFile, F16).</summary>
    internal const int MaxLineBytes = 4096;

    /// <summary>Entry point: returns 0 in every case.</summary>
    public static int Main(string[] args)
    {
        try
        {
            Run(args);
        }
        catch (Exception)
        {
            // Required: the hook must never fail or print; a lost event is preferable to a blocked session.
        }

        return 0;
    }

    private static void Run(string[] args)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        byte[] input = ReadStdin();
        HookRecord? record = BuildRecord(ArgValue(args, "--event"), ArgValue(args, "--kind"), input, now.ToUnixTimeMilliseconds());
        if (record is null)
        {
            return;
        }

        if (CollectsProcesses(record.Ev))
        {
            record = AddProcesses(record);
        }

        byte[] line = Serialize(record);
        string dir = EventsDir();
        Directory.CreateDirectory(dir);
        string file = "events-" + now.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".jsonl";
        AppendWriter.Append(Path.Combine(dir, file), line);

        // After the event line, so a slow or missing app costs the event nothing.
        if (record.Ev == "PermissionRequest" && AskOf(record, input) is { } ask)
        {
            AskPipe.Send(Path.GetDirectoryName(dir)!, ask);
        }
    }

    private static AskRecord? AskOf(HookRecord record, byte[] input)
    {
        if (record.Tool is null || input.Length == 0)
        {
            return null;
        }

        using JsonDocument doc = JsonDocument.Parse(input);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("tool_input", out JsonElement toolInput))
        {
            return null;
        }

        string? summary = InputSummary.Make(record.Tool, toolInput);
        AskedQuestion[]? questions = InputSummary.Questions(record.Tool, toolInput);
        return summary is null && questions is null
            ? null
            : new AskRecord(record.Sid, record.Aid, record.Tool, record.Ts, summary, questions);
    }

    /// <summary>SessionEnd has a 1.5 s budget in Claude Code, so it appends without a process snapshot (F1).</summary>
    internal static bool CollectsProcesses(string ev) => !string.Equals(ev, "SessionEnd", StringComparison.Ordinal);

    private static HookRecord AddProcesses(HookRecord record)
    {
        try
        {
            (int? hostPid, long?[][]? ancestors) = ProcessSnapshot.Collect();
            return record with { HostPid = hostPid, Ancestors = ancestors };
        }
        catch (Exception)
        {
            // The event line matters more than the process data: write it with both values null.
            return record;
        }
    }

    private static byte[] ReadStdin()
    {
        // Raw bytes, so the console code page never affects decoding.
        using Stream stdin = Console.OpenStandardInput();
        using var buffer = new MemoryStream();
        stdin.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static HookRecord? BuildRecord(string? argEvent, string? kind, byte[] input, long ts)
    {
        string? sid = null;
        string? aid = null;
        string? tool = null;
        string? cwd = null;
        string? pm = null;
        string? stdinEvent = null;
        string? agentType = null;
        string? sessionTitle = null;
        int? subagentTasks = null;
        if (input.Length > 0)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(input);
                JsonElement root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    sid = Text(root, "session_id");
                    aid = Text(root, "agent_id");
                    tool = Text(root, "tool_name");
                    cwd = Text(root, "cwd");
                    pm = Text(root, "permission_mode");
                    stdinEvent = Text(root, "hook_event_name");
                    agentType = Text(root, "agent_type");
                    sessionTitle = Text(root, "session_title");
                    subagentTasks = CountSubagentTasks(root);
                }
            }
            catch (JsonException)
            {
                // Unparsable stdin: the record carries the event name only.
            }
        }

        string? ev = string.IsNullOrEmpty(argEvent) ? stdinEvent : argEvent;
        if (string.IsNullOrEmpty(ev))
        {
            return null;
        }

        return new HookRecord(2, ts, ev, sid ?? string.Empty, aid, tool, cwd, pm, kind, null, null, agentType,
            ev == "SessionStart" ? sessionTitle : null, ev == "Stop" ? subagentTasks : null);
    }

    /// <summary>Only each element's type is read; description, command and the rest are never touched (F15).</summary>
    private static int? CountSubagentTasks(JsonElement root)
    {
        if (!root.TryGetProperty("background_tasks", out JsonElement tasks) || tasks.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        int count = 0;
        foreach (JsonElement task in tasks.EnumerateArray())
        {
            if (task.ValueKind == JsonValueKind.Object && Text(task, "type") == "subagent")
            {
                count++;
            }
        }

        return count;
    }

    private static string? Text(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? ArgValue(string[] args, string name)
    {
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (string.Equals(args[i], name, StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    /// <summary>Serializes with a trailing newline, shortening the longest string value until the escaped line fits.</summary>
    private static byte[] Serialize(HookRecord record)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(record, HookJsonContext.Default.HookRecord);
        while (json.Length + 1 >= MaxLineBytes)
        {
            // Values are cut, never the structure, so the line stays valid JSON. Each pass removes at least one char.
            record = ShrinkLongest(record, json.Length + 1 - MaxLineBytes + 1);
            json = JsonSerializer.SerializeToUtf8Bytes(record, HookJsonContext.Default.HookRecord);
        }

        byte[] line = new byte[json.Length + 1];
        json.CopyTo(line, 0);
        line[json.Length] = (byte)'\n';
        return line;
    }

    private static HookRecord ShrinkLongest(HookRecord r, int excessBytes)
    {
        string?[] values = { r.Ev, r.Sid, r.Aid, r.Tool, r.Cwd, r.Pm, r.Kind, r.AgentType, r.SessionTitle };
        int longest = 0;
        for (int i = 1; i < values.Length; i++)
        {
            if ((values[i]?.Length ?? 0) > (values[longest]?.Length ?? 0))
            {
                longest = i;
            }
        }

        string value = values[longest] ?? string.Empty;
        int keep = Math.Max(0, value.Length - Math.Max(1, excessBytes));
        if (keep > 0 && char.IsHighSurrogate(value[keep - 1]))
        {
            keep--;
        }

        values[longest] = value.Substring(0, keep);
        return r with
        {
            Ev = values[0] ?? string.Empty,
            Sid = values[1] ?? string.Empty,
            Aid = values[2],
            Tool = values[3],
            Cwd = values[4],
            Pm = values[5],
            Kind = values[6],
            AgentType = values[7],
            SessionTitle = values[8],
        };
    }

    private static string EventsDir()
    {
        // Same source as Core.Io.Paths: LOCALAPPDATA first, the shell folder only when it is missing (F16).
        string? local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (string.IsNullOrWhiteSpace(local))
        {
            local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        return Path.Combine(local, "agentview", "events");
    }
}
