using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Core.Time;
using AgentView.Installer;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests.Tester;

/// <summary>
/// F16 hook setup through the public installer API in a fake home (settings.json, backup, install_state.json, events) with the
/// private copy of the hook exe, plus the hook exe side of F15 (what a hook line may hold). HookInstallTests and the Ingest
/// HookInstallerTests already cover the byte-exact round trip, the single-backup rule, the retry and the non-JSON cases; this
/// file adds the command format, every HookStatus value reproduced from a real file state, the creation format, one-line
/// files, duplicate keys, and the TA16-1 normalisation matrix (PM decision 23: same tree, line ending, indent width, BOM and
/// value text; the bytes of a hand-written layout may change).
/// </summary>
public sealed class F16_HookSetupTests
{
    private static readonly TimeSpan HookTimeout = TimeSpan.FromSeconds(60);
    private static readonly string[] AppEvents =
    {
        "PermissionRequest", "PostToolUse", "PostToolUseFailure", "Stop", "SessionEnd", "SubagentStart", "SubagentStop", "Notification",
        "SessionStart", "StopFailure",
    };

    private const string HandWritten =
        "{\n" +
        "  \"model\": \"opus\",\n" +
        "  \"note\": \"한글 😀 <a+b&c>\",\n" +
        "  \"numbers\": [1.0, 1e3, 18446744073709551616],\n" +
        "  \"env\": { \"A\": \"1\", \"B\": [] },\n" +
        "  \"hooks\": {\n" +
        "    \"PreToolUse\": [ { \"matcher\": \"*\", \"hooks\": [ { \"type\": \"command\", \"command\": \"guard.exe\" } ] } ]\n" +
        "  }\n" +
        "}\n";

    [Fact]
    public void Install_WritesTenMarkedCommands_InTheSpecFormat_AsyncAndObserveOnly_TA16_5()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);

        JsonNode root = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        JsonObject hooks = root["hooks"]!.AsObject();
        Assert.Equal(AppEvents.OrderBy(e => e, StringComparer.Ordinal), hooks.Select(p => p.Key).OrderBy(e => e, StringComparer.Ordinal));
        string exe = Path.Combine(HookExe.Directory, HookExe.FileName).Replace('\\', '/');
        foreach (string ev in AppEvents)
        {
            JsonObject group = Assert.Single(hooks[ev]!.AsArray())!.AsObject();
            JsonObject hook = Assert.Single(group["hooks"]!.AsArray())!.AsObject();
            string expected = "\"" + exe + "\" --av-hook agentview-v1 --event " + ev + (ev == "Notification" ? " --kind idle_prompt" : string.Empty);
            Assert.Equal(expected, (string)hook["command"]!);
            Assert.Equal("command", (string)hook["type"]!);
            Assert.True((bool)hook["async"]!);
            Assert.Equal(new[] { "async", "command", "timeout", "type" }, hook.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal(ev == "Notification" ? "idle_prompt" : null, (string?)group["matcher"]);
        }

        // install_state.json (source of truth for "installed") under the app data folder.
        JsonNode state = JsonNode.Parse(File.ReadAllText(Path.Combine(home.Paths.AppDataDir, HookInstaller.InstallStateFileName)))!;
        Assert.Equal("agentview-v1", (string)state["marker"]!);
        Assert.Equal(exe, ((string)state["hook_cmd_path"]!).Replace('\\', '/'));
        Assert.Equal(AppEvents, state["events"]!.AsArray().Select(n => (string)n!).ToArray());
        Assert.Equal(home.T0, (long)state["installed_at_ms"]!);
    }

    [Fact]
    public void HookExe_IsObserveOnly_NoStdoutNoStderrExitZero_EvenOnBrokenInput_TA16_5()
    {
        using var home = new Home();
        foreach (byte[] stdin in new[]
                 {
                     Encoding.UTF8.GetBytes("{\"session_id\":\"s1\",\"hook_event_name\":\"Stop\",\"cwd\":\"C:\\\\work\\\\demo\"}"),
                     Encoding.UTF8.GetBytes("this is not json"),
                     Array.Empty<byte>(),
                 })
        {
            (int exit, string stdout, string stderr) = RunHook(home, new[] { "--av-hook", "agentview-v1", "--event", "Stop" }, stdin);
            Assert.Equal(0, exit);
            Assert.Equal(string.Empty, stdout);
            Assert.Equal(string.Empty, stderr);
        }

        // Without any event name the hook still exits 0 silently and writes nothing.
        (int exitNoEvent, string outNoEvent, string errNoEvent) = RunHook(home, new[] { "--av-hook", "agentview-v1" }, new byte[] { 0x7B, 0x7D });
        Assert.Equal((0, string.Empty, string.Empty), (exitNoEvent, outNoEvent, errNoEvent));
    }

    [Fact]
    public void HookExe_StoresOnlyTheAllowedFields_NeverToolInputOrBody_TA15_3()
    {
        using var home = new Home();
        var payload = new JsonObject
        {
            ["session_id"] = "sid-1",
            ["hook_event_name"] = "PostToolUse",
            ["agent_id"] = "agent-1",
            ["tool_name"] = "Bash",
            ["cwd"] = Home.Cwd,
            ["permission_mode"] = "default",
            ["tool_input"] = new JsonObject { ["command"] = "SECRET-TOOL-INPUT" },
            ["tool_response"] = "SECRET-TOOL-OUTPUT",
            ["prompt"] = "SECRET-USER-PROMPT",
            ["message"] = "SECRET-MESSAGE-BODY",
            ["transcript_path"] = @"C:\Users\x\.claude\projects\y\z.jsonl",
        };
        (int exit, _, _) = RunHook(home, new[] { "--av-hook", "agentview-v1", "--event", "PostToolUse" }, Encoding.UTF8.GetBytes(payload.ToJsonString()));
        Assert.Equal(0, exit);

        string text = string.Concat(Directory.EnumerateFiles(home.Paths.EventsDir).Select(File.ReadAllText));
        Assert.DoesNotContain("SECRET", text, StringComparison.Ordinal);
        Assert.DoesNotContain("transcript", text, StringComparison.OrdinalIgnoreCase);
        JsonObject line = JsonNode.Parse(text.Trim())!.AsObject();
        Assert.Equal(new[] { "agent_type", "aid", "ancestors", "bg_subagents", "cwd", "ev", "host_pid", "kind", "pm", "session_title", "sid", "tool", "ts", "v" }, line.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(("PostToolUse", "sid-1", "agent-1", "Bash", Home.Cwd, "default", null),
                     ((string)line["ev"]!, (string)line["sid"]!, (string?)line["aid"], (string?)line["tool"], (string?)line["cwd"], (string?)line["pm"], (string?)line["kind"]));
    }

    [Fact]
    public void HookExe_NotificationKindComesFromTheCommandArgument_TA15_3()
    {
        using var home = new Home();
        (int exit, _, _) = RunHook(home, new[] { "--av-hook", "agentview-v1", "--event", "Notification", "--kind", "idle_prompt" },
                                   Encoding.UTF8.GetBytes("{\"session_id\":\"s2\",\"message\":\"SECRET-NOTE\"}"));
        Assert.Equal(0, exit);
        string text = string.Concat(Directory.EnumerateFiles(home.Paths.EventsDir).Select(File.ReadAllText));
        Assert.Equal("idle_prompt", (string?)JsonNode.Parse(text.Trim())!["kind"]);
        Assert.DoesNotContain("SECRET", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FreshSettings_AreCreatedLfTwoSpacesNoBomNoBackup_TA16_4()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.False(File.Exists(home.Paths.ClaudeSettings));

        InstallResult result = installer.Install(home.Paths, RunMode.Dev);
        Assert.True(result.Ok, result.ReasonKey);
        Assert.Null(result.BackupPath);
        Assert.False(File.Exists(home.Paths.ClaudeSettings + HookInstaller.BackupSuffix));

        byte[] bytes = File.ReadAllBytes(home.Paths.ClaudeSettings);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        string text = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text, StringComparison.Ordinal);
        Assert.StartsWith("{\n  \"hooks\": {\n    \"PermissionRequest\": [\n      {\n        \"hooks\": [", text, StringComparison.Ordinal);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void Install_BacksUpTheOriginalBytesOnce_NextToSettings_TA16_4()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        byte[] original = Encoding.UTF8.GetBytes(HandWritten);
        WriteSettings(home, original);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));

        InstallResult result = installer.Install(home.Paths, RunMode.Dev);
        Assert.True(result.Ok, result.ReasonKey);
        Assert.Equal(home.Paths.ClaudeSettings + ".agentview.bak", result.BackupPath);
        Assert.Equal(original, File.ReadAllBytes(result.BackupPath!));
        Assert.Equal(new[] { "settings.json", "settings.json.agentview.bak" },
                     Directory.EnumerateFiles(home.Paths.ClaudeRoot).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void OneLineSettings_StayOneLine_InstallAndUninstall_TA16_1()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        const string OneLine = "{\"model\":\"opus\",\"note\":\"한글 😀\",\"n\":[1.0,1e3]}";
        WriteSettings(home, Encoding.UTF8.GetBytes(OneLine));
        var installer = new HookInstaller(new FakeClock(home.T0, 0));

        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        string installed = File.ReadAllText(home.Paths.ClaudeSettings, Encoding.UTF8);
        Assert.DoesNotContain('\n', installed);
        Assert.DoesNotContain('\r', installed);
        Assert.DoesNotContain("  ", installed.Replace("한글 😀", string.Empty), StringComparison.Ordinal);
        Assert.Contains("\"n\":[1.0,1e3]", installed, StringComparison.Ordinal);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

        Assert.True(installer.Uninstall(home.Paths).Ok);
        Assert.Equal(OneLine, File.ReadAllText(home.Paths.ClaudeSettings, Encoding.UTF8));
    }

    [Fact]
    public void DuplicateKeySettings_StopTheInstall_FileUntouched_NoBackupNoState_TA16_7()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        byte[] original = Encoding.UTF8.GetBytes("{\n  \"model\": \"a\",\n  \"model\": \"b\",\n  \"hooks\": {}\n}\n");
        WriteSettings(home, original);
        DateTime stamp = File.GetLastWriteTimeUtc(home.Paths.ClaudeSettings);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));

        InstallResult result = installer.Install(home.Paths, RunMode.Dev);
        Assert.False(result.Ok);
        Assert.Equal("install.settings_duplicate_key", result.ReasonKey);
        Assert.Equal(original, File.ReadAllBytes(home.Paths.ClaudeSettings));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(home.Paths.ClaudeSettings));
        Assert.False(File.Exists(home.Paths.ClaudeSettings + HookInstaller.BackupSuffix));
        Assert.False(File.Exists(Path.Combine(home.Paths.AppDataDir, HookInstaller.InstallStateFileName)));
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(home.Paths, RunMode.Dev));

        // Duplicate key nested inside a hooks entry is found as well.
        byte[] nested = Encoding.UTF8.GetBytes("{\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"type\":\"x\"}]}]}}");
        WriteSettings(home, nested);
        Assert.Equal("install.settings_duplicate_key", installer.Install(home.Paths, RunMode.Dev).ReasonKey);
        Assert.Equal(nested, File.ReadAllBytes(home.Paths.ClaudeSettings));
        Assert.False(installer.Uninstall(home.Paths).Ok);
        Assert.Equal(nested, File.ReadAllBytes(home.Paths.ClaudeSettings));
    }

    [Fact]
    public void HooksThatAreNotAnObject_StopTheInstall_FileUntouched()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        byte[] original = Encoding.UTF8.GetBytes("{\n  \"hooks\": [1, 2]\n}\n");
        WriteSettings(home, original);

        InstallResult result = new HookInstaller(new FakeClock(home.T0, 0)).Install(home.Paths, RunMode.Dev);
        Assert.False(result.Ok);
        Assert.Equal("install.hooks_not_object", result.ReasonKey);
        Assert.Equal(original, File.ReadAllBytes(home.Paths.ClaudeSettings));
        Assert.False(File.Exists(home.Paths.ClaudeSettings + HookInstaller.BackupSuffix));
    }

    [Fact]
    public void CheckStatus_NotInstalled_WhenNoFileOrNoMarkedGroup_AndNeverWritesSettings_TA16_6()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(home.Paths, RunMode.Dev));
        Assert.False(File.Exists(home.Paths.ClaudeSettings));

        byte[] original = Encoding.UTF8.GetBytes(HandWritten);
        WriteSettings(home, original);
        DateTime stamp = File.GetLastWriteTimeUtc(home.Paths.ClaudeSettings);
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(home.Paths, RunMode.Dev));
        Assert.True(installer.SelfTest(home.Paths, RunMode.Dev, HookTimeout));
        Assert.Equal(original, File.ReadAllBytes(home.Paths.ClaudeSettings));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(home.Paths.ClaudeSettings));
        Assert.False(File.Exists(home.Paths.ClaudeSettings + HookInstaller.BackupSuffix));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{ \"hooks\": { // comment\n } }")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"a\": 1, \"a\": 2 }")]
    public void CheckStatus_SettingsUnreadable_ForUnparsableOrDuplicateKeyText_TA16_6(string text)
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        WriteInstallRecord(home);
        WriteSettings(home, Encoding.UTF8.GetBytes(text));
        Assert.Equal(HookStatus.SettingsUnreadable, new HookInstaller(new FakeClock(home.T0, 0)).CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void CheckStatus_SettingsUnreadable_ForInvalidUtf8_TA16_6()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        WriteInstallRecord(home);
        WriteSettings(home, new byte[] { 0x7B, 0x22, 0x61, 0x22, 0x3A, 0x22, 0xFF, 0xFE, 0x22, 0x7D });
        Assert.Equal(HookStatus.SettingsUnreadable, new HookInstaller(new FakeClock(home.T0, 0)).CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void CheckStatus_EveryHookStatusIsReproducedFromARealFileState_InSpecOrder_TA16_6()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        string installedText = File.ReadAllText(home.Paths.ClaudeSettings, Encoding.UTF8);

        // Ok: ten groups, exe present, events dir writable, no failed self test yet.
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));
        Assert.True(installer.SelfTest(home.Paths, RunMode.Dev, HookTimeout));
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

        // SelftestFailed: a self test that cannot finish inside its timeout.
        Assert.False(installer.SelfTest(home.Paths, RunMode.Dev, TimeSpan.FromMilliseconds(1)));
        Assert.Equal(HookStatus.SelftestFailed, installer.CheckStatus(home.Paths, RunMode.Dev));
        Assert.True(installer.SelfTest(home.Paths, RunMode.Dev, HookTimeout));
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

        // EventsDirUnwritable: a file occupies the events folder path.
        string events = home.Paths.EventsDir;
        string parked = events + ".parked";
        if (Directory.Exists(events))
        {
            Directory.Move(events, parked);
        }

        File.WriteAllText(events, "not a folder");
        Assert.Equal(HookStatus.EventsDirUnwritable, installer.CheckStatus(home.Paths, RunMode.Dev));
        File.Delete(events);
        if (Directory.Exists(parked))
        {
            Directory.Move(parked, events);
        }

        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

        // ExeMissing (a): the install points at a different hook folder than the current one.
        string other = Path.Combine(Path.GetTempPath(), "agentview-g5-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(other);
        try
        {
            Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, other);
            Assert.Equal(HookStatus.ExeMissing, installer.CheckStatus(home.Paths, RunMode.Dev));
            Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, HookExe.Directory);
            Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

            // ExeMissing (b): installed against a folder without the exe.
            Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, other);
            Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
            Assert.Equal(HookStatus.ExeMissing, installer.CheckStatus(home.Paths, RunMode.Dev));
            Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, HookExe.Directory);
            Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        }
        finally
        {
            Directory.Delete(other, recursive: true);
        }

        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));

        // Partial: one app group removed by hand.
        JsonNode root = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        root["hooks"]!.AsObject().Remove("Stop");
        File.WriteAllText(home.Paths.ClaudeSettings, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Assert.Equal(HookStatus.Partial, installer.CheckStatus(home.Paths, RunMode.Dev));

        // Disabled wins over Partial.
        root["disableAllHooks"] = true;
        File.WriteAllText(home.Paths.ClaudeSettings, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Assert.Equal(HookStatus.Disabled, installer.CheckStatus(home.Paths, RunMode.Dev));

        // disableAllHooks false is not "disabled".
        root["disableAllHooks"] = false;
        File.WriteAllText(home.Paths.ClaudeSettings, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Assert.Equal(HookStatus.Partial, installer.CheckStatus(home.Paths, RunMode.Dev));

        // SettingsUnreadable wins over everything.
        File.WriteAllText(home.Paths.ClaudeSettings, "{ broken", new UTF8Encoding(false));
        Assert.Equal(HookStatus.SettingsUnreadable, installer.CheckStatus(home.Paths, RunMode.Dev));

        // Back to the installed text: Ok again (reinstall path after a repair).
        File.WriteAllText(home.Paths.ClaudeSettings, installedText, new UTF8Encoding(false));
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void Disabled_IsReported_WhenAllGroupsArePresent_TA16_6()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        JsonNode root = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        root["disableAllHooks"] = true;
        File.WriteAllText(home.Paths.ClaudeSettings, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Assert.Equal(HookStatus.Disabled, installer.CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void Partial_AlsoWhenNotificationGroupLacksTheIdlePromptMatcher_TA16_6()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        JsonNode root = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        root["hooks"]!["Notification"]![0]!["matcher"] = "permission_prompt";
        File.WriteAllText(home.Paths.ClaudeSettings, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Assert.Equal(HookStatus.Partial, installer.CheckStatus(home.Paths, RunMode.Dev));
    }

    [Fact]
    public void UninstallThenReinstall_StatusGoesNotInstalledThenOk_OnlyAppEntriesRemoved_TA16_9()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        WriteSettings(home, Encoding.UTF8.GetBytes(HandWritten));
        var installer = new HookInstaller(new FakeClock(home.T0, 0));

        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));
        Assert.True(installer.Uninstall(home.Paths).Ok);
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(home.Paths, RunMode.Dev));
        Assert.False(File.Exists(Path.Combine(home.Paths.AppDataDir, HookInstaller.InstallStateFileName)));
        JsonNode afterRemoval = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        JsonTreeAssert.Equal(JsonNode.Parse(HandWritten), afterRemoval);
        Assert.Equal("guard.exe", (string)afterRemoval["hooks"]!["PreToolUse"]![0]!["hooks"]![0]!["command"]!);

        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(home.Paths, RunMode.Dev));
        JsonNode reinstalled = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        Assert.Single(reinstalled["hooks"]!["PreToolUse"]!.AsArray());
        foreach (string ev in AppEvents)
        {
            Assert.Single(reinstalled["hooks"]![ev]!.AsArray());
        }
    }

    public static IEnumerable<object[]> Layouts() => new[]
    {
        new object[] { "LF/2 spaces/no BOM", "\n", "  ", false, true },
        new object[] { "CRLF/tab/BOM", "\r\n", "\t", true, true },
        new object[] { "CRLF/3 spaces/no BOM/no final newline", "\r\n", "   ", false, false },
        new object[] { "LF/8 spaces/BOM/no final newline", "\n", "        ", true, false },
    };

    [Theory]
    [MemberData(nameof(Layouts))]
    public void HandWrittenLayouts_InstallThenUninstall_KeepTreeLineEndIndentBomAndValueText_TA16_1_TA16_6(
        string label, string newline, string indent, bool bom, bool finalNewline)
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        string source = HandWritten.Replace("\n", newline, StringComparison.Ordinal).Replace("  ", indent, StringComparison.Ordinal);
        if (!finalNewline)
        {
            source = source.TrimEnd('\r', '\n');
        }

        byte[] original = (bom ? new byte[] { 0xEF, 0xBB, 0xBF } : Array.Empty<byte>()).Concat(Encoding.UTF8.GetBytes(source)).ToArray();
        WriteSettings(home, original);
        var installer = new HookInstaller(new FakeClock(home.T0, 0));

        // Value text survives the install; the app's entries carry the same layout facts.
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok, label);
        AssertLayout(File.ReadAllBytes(home.Paths.ClaudeSettings), newline, indent, bom, finalNewline, label + " installed");
        string installedText = Encoding.UTF8.GetString(File.ReadAllBytes(home.Paths.ClaudeSettings));
        Assert.Contains("\"한글 😀 <a+b&c>\"", installedText, StringComparison.Ordinal);
        Assert.Contains("1e3", installedText, StringComparison.Ordinal);
        Assert.Contains("18446744073709551616", installedText, StringComparison.Ordinal);
        Assert.Contains("1.0", installedText, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(home.Paths.ClaudeSettings + HookInstaller.BackupSuffix));

        Assert.True(installer.Uninstall(home.Paths).Ok, label);
        byte[] after = File.ReadAllBytes(home.Paths.ClaudeSettings);
        JsonTreeAssert.Equal(JsonNode.Parse(HandWritten), JsonNode.Parse(Encoding.UTF8.GetString(after).TrimStart('\uFEFF')));
        AssertLayout(after, newline, indent, bom, finalNewline, label + " removed");
        string text = Encoding.UTF8.GetString(after);
        Assert.Contains("\"한글 😀 <a+b&c>\"", text, StringComparison.Ordinal);
        Assert.Contains("1e3", text, StringComparison.Ordinal);
        Assert.Contains("18446744073709551616", text, StringComparison.Ordinal);
    }

    [Fact]
    public void InstallTwiceFromAnUninstalledAndAnInstalledState_NeverDuplicatesAppEntries_TA16_2()
    {
        using var home = new Home();
        using var dev = new DevHookDir(HookExe.Directory);
        WriteSettings(home, Encoding.UTF8.GetBytes(HandWritten));
        var installer = new HookInstaller(new FakeClock(home.T0, 0));
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        Assert.True(installer.Install(home.Paths, RunMode.Dev).Ok);
        JsonNode root = JsonNode.Parse(File.ReadAllText(home.Paths.ClaudeSettings))!;
        int marked = root["hooks"]!.AsObject().SelectMany(p => p.Value!.AsArray())
            .SelectMany(g => g!["hooks"]!.AsArray()).Count(h => ((string)h!["command"]!).Contains("--av-hook agentview-v1", StringComparison.Ordinal));
        Assert.Equal(10, marked);
    }

    private static void AssertLayout(byte[] bytes, string newline, string indent, bool bom, bool finalNewline, string label)
    {
        Assert.Equal(bom, bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        string text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
        int lf = text.Count(c => c == '\n');
        int crlf = CountOf(text, "\r\n");
        Assert.True(newline == "\r\n" ? crlf == lf : crlf == 0, label + ": line ending");
        Assert.Equal(finalNewline, text.EndsWith("\n", StringComparison.Ordinal));
        string[] lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        string firstIndented = lines.Skip(1).First(l => l.Length > 0 && l[0] is ' ' or '\t');
        string lead = new string(firstIndented.TakeWhile(c => c is ' ' or '\t').ToArray());
        Assert.True(lead == indent, label + ": first indent unit '" + lead.Replace("\t", "\\t") + "'");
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

    // Unreadable settings count as broken only when the app has an install record (R49).
    private static void WriteInstallRecord(Home home)
    {
        Directory.CreateDirectory(home.Paths.AppDataDir);
        File.WriteAllText(Path.Combine(home.Paths.AppDataDir, HookInstaller.InstallStateFileName),
            "{\"marker\":\"agentview-v1\",\"hook_cmd_path\":\"x\",\"events\":[],\"installed_at_ms\":1}");
    }

    private static void WriteSettings(Home home, byte[] content)
    {
        Directory.CreateDirectory(home.Paths.ClaudeRoot);
        File.WriteAllBytes(home.Paths.ClaudeSettings, content);
    }

    // Runs the private hook exe with stdout and stderr captured (HookExe.Run discards them).
    private static (int Exit, string Stdout, string Stderr) RunHook(Home home, IReadOnlyList<string> args, byte[] stdin)
    {
        var info = new ProcessStartInfo(Path.Combine(HookExe.Directory, HookExe.FileName))
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        info.Environment["LOCALAPPDATA"] = home.LocalAppData;
        using Process process = Process.Start(info) ?? throw new InvalidOperationException("The hook process did not start.");
        process.StandardInput.BaseStream.Write(stdin, 0, stdin.Length);
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit((int)HookTimeout.TotalMilliseconds))
        {
            process.Kill();
            throw new TimeoutException("The hook process did not exit within " + HookTimeout + ".");
        }

        process.WaitForExit();
        return (process.ExitCode, stdout.GetAwaiter().GetResult(), stderr.GetAwaiter().GetResult());
    }

    // AGENTVIEW_HOOK_DIR names the private copy for one test and is restored afterwards (tests here run one at a time).
    private sealed class DevHookDir : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HookInstaller.DevHookDirVariable);

        public DevHookDir(string dir) => Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, dir);

        public void Dispose() => Environment.SetEnvironmentVariable(HookInstaller.DevHookDirVariable, _previous);
    }
}
