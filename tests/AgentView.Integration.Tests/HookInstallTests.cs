using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Time;
using AgentView.Core.Types;
using AgentView.Installer;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>
/// E2E-5: an existing settings.json in the fake home -> HookInstaller.Install (dev mode, private hook copy) -> SelfTest ->
/// CheckStatus Ok -> the installed command run as Claude Code would -> event file -> Engine -> Uninstall (F16, TA16-1,
/// TA16-4, TA16-6). A file already in the formatter's layout comes back byte for byte; any other layout comes back with the
/// same tree, line ending, indent width and BOM state (the TA16-1 wording) and the same value text (TA16-6).
/// </summary>
public sealed class HookInstallTests
{
    private static readonly TimeSpan HookTimeout = TimeSpan.FromSeconds(60);

    // Formatter layout (one value per line, four spaces, CRLF), with another tool's hook on an app event, non-ASCII text,
    // number spellings and <+& (TA16-1, TA16-6).
    private static readonly string Canonical = string.Join("\r\n",
        "{",
        "    \"model\": \"opus\",",
        "    \"note\": \"한글 😀 <a+b&c>\",",
        "    \"numbers\": [",
        "        1.0,",
        "        1e3,",
        "        18446744073709551616",
        "    ],",
        "    \"hooks\": {",
        "        \"PostToolUse\": [",
        "            {",
        "                \"matcher\": \"Bash\",",
        "                \"hooks\": [",
        "                    {",
        "                        \"type\": \"command\",",
        "                        \"command\": \"other-tool --log\"",
        "                    }",
        "                ]",
        "            }",
        "        ]",
        "    }",
        "}",
        string.Empty);

    // The same kind of content written by hand: inline arrays and objects.
    private static readonly string Inline = string.Join("\r\n",
        "{",
        "    \"model\": \"opus\",",
        "    \"note\": \"한글 😀 <a+b&c>\",",
        "    \"numbers\": [1.0, 1e3, 18446744073709551616],",
        "    \"hooks\": {",
        "        \"PostToolUse\": [ { \"matcher\": \"Bash\", \"hooks\": [ { \"type\": \"command\", \"command\": \"other-tool --log\" } ] } ],",
        "        \"PreToolUse\": [ { \"matcher\": \"*\", \"hooks\": [ { \"type\": \"command\", \"command\": \"guard.exe\" } ] } ]",
        "    }",
        "}",
        string.Empty);

    [Fact]
    public void InstallSelfTestRunUninstall_HookLineReachesEngine_SettingsBytesRestored_TA16_1_TA16_4()
    {
        using var home = new Home();
        byte[] original = Encoding.UTF8.GetBytes(Canonical);
        WriteSettings(home, original);
        using var devDir = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(home.Paths, RunMode.Dev));

        InstallResult installed = installer.Install(home.Paths, RunMode.Dev);
        Assert.True(installed.Ok, installed.ReasonKey);
        Assert.Equal(home.Paths.ClaudeSettings + HookInstaller.BackupSuffix, installed.BackupPath);
        Assert.Equal(original, File.ReadAllBytes(installed.BackupPath!));
        Assert.True(installer.SelfTest(home.Paths, RunMode.Dev, HookTimeout));
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

        // Onboarding finish after the install (F16 order): the baseline skips the self test line.
        World app = World.FirstRun(home, home.T0);
        (string exe, List<string> args) = InstalledCommand(home.Paths.ClaudeSettings, "PostToolUse");
        Assert.True(string.Equals(Path.Combine(HookExe.Directory, HookExe.FileName), exe.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase), exe);
        byte[] stdin = Encoding.UTF8.GetBytes(new JsonObject
        {
            ["session_id"] = "s-hook",
            ["hook_event_name"] = "PostToolUse",
            ["tool_name"] = "Bash",
            ["cwd"] = Home.Cwd,
            ["tool_input"] = new JsonObject { ["command"] = "secret body" },
        }.ToJsonString());
        Assert.Equal(0, HookExe.Run(exe, args, stdin, home.LocalAppData, HookTimeout));

        app.Pump(new SystemClock().WallMs());
        BandModel model = app.Engine.Snapshot();
        SessionView view = Assert.Single(model.Sessions);
        Assert.Equal(("s-hook", Home.Cwd), (view.Sid, view.Cwd));
        Assert.Equal("hatsune_miku", Assert.Single(model.Assignments).CharId);
        string eventText = string.Concat(Directory.EnumerateFiles(home.Paths.EventsDir, "events-*.jsonl").Select(File.ReadAllText));
        Assert.Contains("\"sid\":\"selftest\"", eventText);
        Assert.DoesNotContain("secret body", eventText);

        InstallResult removed = installer.Uninstall(home.Paths);
        Assert.True(removed.Ok, removed.ReasonKey);
        Assert.Equal(original, File.ReadAllBytes(home.Paths.ClaudeSettings));
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void InlineLayout_InstallUninstall_SameTreeLineEndIndentBomAndValueText_TA16_1_TA16_6()
    {
        using var home = new Home();
        WriteSettings(home, Encoding.UTF8.GetBytes(Inline));
        using var devDir = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));

        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        string installedText = File.ReadAllText(home.Paths.ClaudeSettings, Encoding.UTF8);
        Assert.Contains("\"note\": \"한글 😀 <a+b&c>\"", installedText, StringComparison.Ordinal);
        Assert.Contains("1e3", installedText, StringComparison.Ordinal);
        Assert.True(installer.Uninstall(home.Paths).Ok);

        byte[] after = File.ReadAllBytes(home.Paths.ClaudeSettings);
        JsonTreeAssert.Equal(JsonNode.Parse(Inline), JsonNode.Parse(after));
        Assert.False(after.Length >= 3 && after[0] == 0xEF && after[1] == 0xBB && after[2] == 0xBF);
        string text = Encoding.UTF8.GetString(after);
        Assert.Equal(text.Split('\n').Length - 1, CountOf(text, "\r\n"));
        Assert.StartsWith("{\r\n    \"model\"", text, StringComparison.Ordinal);
        Assert.Contains("\"note\": \"한글 😀 <a+b&c>\"", text, StringComparison.Ordinal);
        Assert.Contains("        1.0,\r\n        1e3,\r\n        18446744073709551616\r\n", text, StringComparison.Ordinal);
    }

    private static void WriteSettings(Home home, byte[] content)
    {
        Directory.CreateDirectory(home.Paths.ClaudeRoot);
        File.WriteAllBytes(home.Paths.ClaudeSettings, content);
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    // The marked command of eventName in settings.json, split like a shell would: quoted exe path, then plain arguments.
    private static (string Exe, List<string> Args) InstalledCommand(string settingsPath, string eventName)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(settingsPath))!;
        string command = root["hooks"]![eventName]!.AsArray()
            .SelectMany(group => group!["hooks"]!.AsArray())
            .Select(hook => (string)hook!["command"]!)
            .Single(c => c.Contains("--av-hook " + HookInstaller.Marker, StringComparison.Ordinal));
        Assert.StartsWith("\"", command, StringComparison.Ordinal);
        int close = command.IndexOf('"', 1);
        string exe = command.Substring(1, close - 1);
        List<string> args = command.Substring(close + 1).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        return (exe, args);
    }

    // AGENTVIEW_HOOK_DIR is read by HookInstaller from the process environment; it points at the private copy for one test
    // and is restored afterwards (tests in this assembly run one at a time).
    private sealed class DevHookDir : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HookInstaller.DevHookDirVariable);

        public DevHookDir(string dir) => Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, dir);

        public void Dispose() => Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, _previous);
    }
}
