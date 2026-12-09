using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.TestKit;

// Process based tests and shared static state (AppLog) run serially for deterministic results.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace AgentView.Ingest.Tests;

/// <summary>Shared helpers: repo paths, synthetic fixtures, temp Paths and hook process runner.</summary>
internal static class TestSupport
{
    /// <summary>2026-11-09T00:00:00Z.</summary>
    public const long Day0Ms = 1_794_182_400_000;

    public const long DayMs = 24L * 60 * 60 * 1000;

    /// <summary>Body marker placed in text/input/thinking/content fields; it must never appear in any output.</summary>
    public const string BodyMarker = "BODY-MARKER-7f3a";

    public static readonly TokenWeights Ones = new(1, 1, 1, 1);

    public static string RepoRoot()
    {
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AgentView.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("AgentView.sln not found above " + AppContext.BaseDirectory);
    }

    private static readonly Lazy<string> PrivateHook = new(() =>
    {
        string? overridePath = Environment.GetEnvironmentVariable("AGENTVIEW_HOOK_EXE");
        string source = !string.IsNullOrWhiteSpace(overridePath)
            ? overridePath
            : Newest(Path.Combine(RepoRoot(), "src", "AgentView.Hook", "bin", "Debug"), "agentview-hook.exe",
                "Build src/AgentView.Hook/AgentView.Hook.csproj (Debug) before running these tests.");

        // Smoke run without an event name: a usable copy exits 0 and writes nothing.
        return ExeCopies.Copy(source, exe => RunProcess(exe, Array.Empty<string>(), Array.Empty<byte>(),
            Path.Combine(Path.GetDirectoryName(exe)!, "smoke-local"), TimeSpan.FromSeconds(60)));
    });

    private static readonly Lazy<string> PrivateBench = new(() =>
        ExeCopies.Copy(
            Newest(Path.Combine(RepoRoot(), "tests", "AgentView.Ingest.Tests", "AppendBench", "bin"), "AppendBench.exe",
                "AppendBench is built through the test project reference."),
            exe => RunProcess(exe, new[] { "plan1", Path.Combine(Path.GetDirectoryName(exe)!, "smoke.jsonl"), "1", "smoke", "100" },
                Encoding.UTF8.GetBytes("go\n"), Path.GetDirectoryName(exe)!, TimeSpan.FromSeconds(60))));

    /// <summary>
    /// A private copy of the built hook exe (AGENTVIEW_HOOK_EXE when set, otherwise the newest agentview-hook.exe under the
    /// hook project's Debug output; the exact folder is not a constant, F16 #14). Tests never run the shared build output
    /// directly: a concurrent solution build rewrites it mid-run and the child then fails to start.
    /// </summary>
    public static string HookExe() => PrivateHook.Value;

    /// <summary>A private copy of the M1 helper exe (same reason as HookExe).</summary>
    public static string AppendBenchExe() => PrivateBench.Value;

    public static Paths PathsIn(TempDirectory temp)
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["APPDATA"] = temp.Combine("roaming"),
            ["LOCALAPPDATA"] = temp.Combine("local"),
            ["USERPROFILE"] = temp.Combine("home"),
        };
        return Paths.Resolve(name => env.TryGetValue(name, out string? value) ? value : null);
    }

    public static TimingConfig Timing() => new(
        1, 12, 60, 180, 10, 180, 3,
        new PollConfig(2, 3, 3, 30, 30, 1),
        new IngestTiming(7, 7),
        new SaveTiming(10, 60));

    public static string Iso(long ms) =>
        DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    /// <summary>Synthetic assistant record shaped after docs/reference/transcript_jsonl_schema.json.</summary>
    public static string Assistant(string sid, string msgId, long ts, long input = 10, long output = 20, long cacheCreate = 0,
                                   long cacheRead = 0, string stopReason = "tool_use", string? askId = null, string cwd = "C:/work/demo",
                                   string? entrypoint = "cli", string? agentId = null)
    {
        var content = new JsonArray
        {
            new JsonObject { ["type"] = "thinking", ["thinking"] = BodyMarker + " thinking" },
            new JsonObject { ["type"] = "text", ["text"] = BodyMarker + " text" },
        };
        if (askId is not null)
        {
            content.Add(new JsonObject
            {
                ["type"] = "tool_use",
                ["id"] = askId,
                ["name"] = "AskUserQuestion",
                ["input"] = new JsonObject { ["question"] = BodyMarker + " question" },
            });
        }

        var usage = new JsonObject
        {
            ["input_tokens"] = input,
            ["cache_creation_input_tokens"] = cacheCreate,
            ["cache_read_input_tokens"] = cacheRead,
            ["output_tokens"] = output,
            ["service_tier"] = "standard",
            // Nested copy of the four keys (TECH_SPEC 2.2 fact 2): must not be counted twice.
            ["iterations"] = new JsonArray(new JsonObject
            {
                ["input_tokens"] = input,
                ["cache_creation_input_tokens"] = cacheCreate,
                ["cache_read_input_tokens"] = cacheRead,
                ["output_tokens"] = output,
            }),
            ["cache_creation"] = new JsonObject { ["ephemeral_5m_input_tokens"] = 999_999 },
        };
        var root = new JsonObject
        {
            ["parentUuid"] = null,
            ["isSidechain"] = agentId is not null,
            ["userType"] = "external",
            ["cwd"] = cwd,
            ["sessionId"] = sid,
            ["version"] = "2.0.0",
            ["gitBranch"] = "main",
            ["type"] = "assistant",
            ["uuid"] = Guid.NewGuid().ToString(),
            ["timestamp"] = Iso(ts),
            ["message"] = new JsonObject
            {
                ["id"] = msgId,
                ["type"] = "message",
                ["role"] = "assistant",
                ["model"] = "claude-test",
                ["content"] = content,
                ["stop_reason"] = stopReason,
                ["usage"] = usage,
            },
        };
        if (entrypoint is not null)
        {
            root["entrypoint"] = entrypoint;
        }

        if (agentId is not null)
        {
            root["agentId"] = agentId;
        }

        return root.ToJsonString();
    }

    /// <summary>Synthetic user record: plain prompt text, or a tool_result for toolUseId, with optional K7 keys.</summary>
    public static string User(string sid, long ts, string? toolUseId = null, string? denial = null, string? interrupted = null,
                              string cwd = "C:/work/demo", string? entrypoint = "cli")
    {
        JsonNode content = toolUseId is null
            ? JsonValue.Create(BodyMarker + " prompt")!
            : new JsonArray(new JsonObject
            {
                ["type"] = "tool_result",
                ["tool_use_id"] = toolUseId,
                ["content"] = BodyMarker + " result",
            });
        var root = new JsonObject
        {
            ["parentUuid"] = null,
            ["isSidechain"] = false,
            ["userType"] = "external",
            ["cwd"] = cwd,
            ["sessionId"] = sid,
            ["type"] = "user",
            ["timestamp"] = Iso(ts),
            ["message"] = new JsonObject { ["role"] = "user", ["content"] = content },
            ["toolUseResult"] = BodyMarker + " tool use result",
        };
        if (entrypoint is not null)
        {
            root["entrypoint"] = entrypoint;
        }

        if (denial is not null)
        {
            root["toolDenialKind"] = denial;
        }

        if (interrupted is not null)
        {
            root["interruptedMessageId"] = interrupted;
        }

        return root.ToJsonString();
    }

    public static string System(string sid, long ts, string subtype) => new JsonObject
    {
        ["type"] = "system",
        ["subtype"] = subtype,
        ["sessionId"] = sid,
        ["timestamp"] = Iso(ts),
        ["content"] = BodyMarker + " system",
        ["durationMs"] = 1234,
    }.ToJsonString();

    public static string Lines(params string[] lines) => string.Concat(lines.Select(l => l + "\n"));

    /// <summary>
    /// Runs an exe with stdin bytes and LOCALAPPDATA redirected. Waits on the exit signal (no fixed sleep) while stdout and
    /// stderr drain concurrently. A child that ends before taking its stdin is reported in StdinError instead of throwing;
    /// a child still running at the deadline is killed and reported with everything it printed.
    /// </summary>
    public static ProcessResult RunProcess(string exe, IEnumerable<string> args, byte[] stdin, string localAppData, TimeSpan timeout)
    {
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["LOCALAPPDATA"] = localAppData;
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Process.Start returned null for " + exe);
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) => AppendLine(stdout, e.Data);
        process.ErrorDataReceived += (_, e) => AppendLine(stderr, e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        string? stdinError = null;
        try
        {
            process.StandardInput.BaseStream.Write(stdin, 0, stdin.Length);
            process.StandardInput.Close();
        }
        catch (IOException ex)
        {
            stdinError = ex.GetType().Name + ": " + ex.Message;
        }

        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException(Path.GetFileName(exe) + " did not exit within " + timeout + "; stdout=[" + Text(stdout) +
                                       "] stderr=[" + Text(stderr) + "] stdinError=[" + stdinError + "]");
        }

        // The parameterless overload also waits until the redirected streams reach end of file.
        process.WaitForExit();
        return new ProcessResult(process.ExitCode, Text(stdout), Text(stderr), stdinError);
    }

    private static void AppendLine(StringBuilder sb, string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (sb)
        {
            sb.Append(sb.Length > 0 ? "\n" : string.Empty).Append(line);
        }
    }

    private static string Text(StringBuilder sb)
    {
        lock (sb)
        {
            return sb.ToString();
        }
    }

    public static string[] EventLines(string localAppData)
    {
        string dir = Path.Combine(localAppData, "agentview", "events");
        if (!Directory.Exists(dir))
        {
            return Array.Empty<string>();
        }

        return Directory.EnumerateFiles(dir, "events-*.jsonl").OrderBy(p => p, StringComparer.Ordinal)
            .SelectMany(p => File.ReadAllText(p, Encoding.UTF8).Split('\n'))
            .Where(l => l.Length > 0)
            .ToArray();
    }

    private static string Newest(string root, string fileName, string hint)
    {
        string? found = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories)
                .Where(p => !p.Replace('\\', '/').Contains("/publish/", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault()
            : null;
        return found ?? throw new FileNotFoundException(fileName + " not found under " + root + ". " + hint);
    }
}
