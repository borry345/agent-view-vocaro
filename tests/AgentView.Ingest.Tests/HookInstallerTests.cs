using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using AgentView.Core.Io;
using AgentView.Installer;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class HookInstallerTests
{
    private const string Marker = "--av-hook agentview-v1";

    // Canonical fixtures (JsonTextFormatter style) with LF newlines and 2-space indent; variants are derived below.
    private const string NoHooks = "{\n  \"apiKeyHelper\": \"echo x\",\n  \"model\": \"opus\",\n  \"env\": {\n    \"A\": \"1\"\n  }\n}\n";

    private const string OtherHookSameEvent =
        "{\n  \"hooks\": {\n    \"Stop\": [\n      {\n        \"hooks\": [\n          {\n            \"type\": \"command\",\n" +
        "            \"command\": \"notify-send done\"\n          }\n        ]\n      }\n    ],\n    \"PreToolUse\": [\n      {\n" +
        "        \"matcher\": \"Bash\",\n        \"hooks\": [\n          {\n            \"type\": \"command\",\n            \"command\": \"lint\"\n" +
        "          }\n        ]\n      }\n    ]\n  },\n  \"theme\": \"dark\"\n}\n";

    // Non-ASCII, emoji, number spellings and HTML-sensitive characters must survive byte for byte (TA16-6).
    private const string Unicode =
        "{\n  \"name\": \"\uD55C\uAE00 \uD83C\uDFB5\",\n  \"ratio\": 1.0,\n  \"big\": 1e3,\n  \"huge\": 92233720368547758070,\n" +
        "  \"html\": \"<a href='x'>+&</a>\",\n  \"list\": [\n    1,\n    2.50\n  ]\n}";

    private static readonly long Now = TestSupport.Day0Ms;

    private static Dictionary<string, string> Fixtures() => new(StringComparer.Ordinal)
    {
        ["no-hooks-lf"] = NoHooks,
        ["other-hook-same-event"] = OtherHookSameEvent,
        ["crlf"] = NoHooks.Replace("\n", "\r\n", StringComparison.Ordinal),
        ["indent-4"] = "{\n    \"apiKeyHelper\": \"echo x\",\n    \"env\": {\n        \"A\": \"1\"\n    }\n}\n",
        ["bom"] = "\uFEFF" + NoHooks,
        ["tab"] = OtherHookSameEvent.Replace("  ", "\t", StringComparison.Ordinal),
        ["empty-object"] = "{}",
        ["compact"] = "{\"theme\":\"dark\",\"n\":[1,2]}",
        ["crlf-other-hook"] = OtherHookSameEvent.Replace("\n", "\r\n", StringComparison.Ordinal),
        ["unicode-numbers"] = Unicode,
    };

    private static (HookInstaller Installer, Paths Paths, string Exe) Create(TempDirectory temp, string? exe = null, bool createExe = true)
    {
        Paths paths = TestSupport.PathsIn(temp);
        string exePath = exe ?? temp.Combine("app", "hook", "agentview-hook.exe");
        if (createExe && exe is null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(exePath)!);
            File.WriteAllBytes(exePath, new byte[] { 0x4D, 0x5A });
        }

        string resolved = exePath;
        var installer = new HookInstaller(new FakeClock(Now, 0), (_, _) => resolved, new FileMover());
        return (installer, paths, exePath);
    }

    private static void WriteSettings(Paths paths, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(paths.ClaudeSettings)!);
        File.WriteAllBytes(paths.ClaudeSettings, Encoding.UTF8.GetBytes(text));
    }

    private static int CountMarked(string settingsPath) =>
        Regex(File.ReadAllText(settingsPath)).Count;

    private static List<string> Regex(string text)
    {
        var found = new List<string>();
        int index = 0;
        while ((index = text.IndexOf(Marker, index, StringComparison.Ordinal)) >= 0)
        {
            found.Add(Marker);
            index += Marker.Length;
        }

        return found;
    }

    [Fact]
    public void InstallThenUninstall_RestoresEveryFixtureByteForByte_TA16_1()
    {
        foreach (KeyValuePair<string, string> fixture in Fixtures())
        {
            using var temp = new TempDirectory();
            (HookInstaller installer, Paths paths, _) = Create(temp);
            WriteSettings(paths, fixture.Value);
            byte[] original = File.ReadAllBytes(paths.ClaudeSettings);

            InstallResult installed = installer.Install(paths, RunMode.Dev);
            Assert.True(installed.Ok, fixture.Key + ": " + installed.ReasonKey);
            Assert.Equal(10, CountMarked(paths.ClaudeSettings));
            JsonTreeAssert.Equal(JsonNode.Parse(Encoding.UTF8.GetString(original).TrimStart('\uFEFF')),
                StripApp(JsonNode.Parse(File.ReadAllText(paths.ClaudeSettings).TrimStart('\uFEFF'))!.AsObject()));

            InstallResult removed = installer.Uninstall(paths);
            Assert.True(removed.Ok, fixture.Key + ": " + removed.ReasonKey);
            Assert.True(original.SequenceEqual(File.ReadAllBytes(paths.ClaudeSettings)), fixture.Key + ": bytes differ after round trip");
        }
    }

    [Fact]
    public void Install_KeepsNonAppTextUnchanged_UnicodeNumbersHtml_TA16_6()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, Unicode);

        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        string text = File.ReadAllText(paths.ClaudeSettings);

        Assert.StartsWith(Unicode.Substring(0, Unicode.LastIndexOf('\n')) + ",\n  \"hooks\": {", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u", text, StringComparison.Ordinal);
    }

    [Fact]
    public void InstallTwice_LeavesOneEntryPerGroup_TA16_2()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, OtherHookSameEvent);

        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);

        Assert.Equal(10, CountMarked(paths.ClaudeSettings));
        JsonObject hooks = JsonNode.Parse(File.ReadAllText(paths.ClaudeSettings))!["hooks"]!.AsObject();
        foreach (string ev in HookInstaller.Events)
        {
            Assert.Single(hooks[ev]!.AsArray(), g => g!.ToJsonString().Contains("agentview-v1", StringComparison.Ordinal));
        }

        Assert.Contains("notify-send done", hooks["Stop"]!.ToJsonString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\n  // comment\n  \"a\": 1\n}\n")]
    [InlineData("{\n  \"a\": 1,\n}\n")]
    [InlineData("not json at all")]
    [InlineData("[1, 2]")]
    public void NonJsonSettings_AreLeftUntouched_NoBackup_TA16_3(string text)
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, text);
        byte[] before = File.ReadAllBytes(paths.ClaudeSettings);

        InstallResult result = installer.Install(paths, RunMode.Dev);

        Assert.False(result.Ok);
        Assert.Equal("install.settings_not_json", result.ReasonKey);
        Assert.Equal(before, File.ReadAllBytes(paths.ClaudeSettings));
        Assert.False(File.Exists(paths.ClaudeSettings + HookInstaller.BackupSuffix));
        // No install record, so an unreadable file counts as "not installed" (R49, P34).
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(paths, RunMode.Dev));
    }

    [Fact]
    public void DuplicateKeys_AreRejectedWithoutException_TA16_7()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, "{\n  \"a\": 1,\n  \"env\": {\n    \"X\": \"1\",\n    \"X\": \"2\"\n  }\n}\n");
        byte[] before = File.ReadAllBytes(paths.ClaudeSettings);

        InstallResult result = installer.Install(paths, RunMode.Dev);

        Assert.False(result.Ok);
        Assert.Equal("install.settings_duplicate_key", result.ReasonKey);
        Assert.Equal(before, File.ReadAllBytes(paths.ClaudeSettings));
        Assert.False(File.Exists(paths.ClaudeSettings + HookInstaller.BackupSuffix));
    }

    [Fact]
    public void CheckStatusDoesNotWrite_InstallLeavesOneBackup_TA16_4()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, NoHooks);
        File.SetLastWriteTimeUtc(paths.ClaudeSettings, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        DateTime mtime = File.GetLastWriteTimeUtc(paths.ClaudeSettings);

        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(paths, RunMode.Dev));
        Assert.Equal(mtime, File.GetLastWriteTimeUtc(paths.ClaudeSettings));

        InstallResult result = installer.Install(paths, RunMode.Dev);
        Assert.Equal(paths.ClaudeSettings + HookInstaller.BackupSuffix, result.BackupPath);
        Assert.Equal(NoHooks, File.ReadAllText(result.BackupPath!));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(paths.ClaudeSettings)!, "*.bak"));
    }

    [Fact]
    public void CheckStatus_PathChange_IsNotOk_TA16_5()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, NoHooks);
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(paths, RunMode.Dev));

        string moved = temp.Combine("moved", "agentview-hook.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
        File.WriteAllBytes(moved, new byte[] { 0x4D, 0x5A });
        var relocated = new HookInstaller(new FakeClock(Now, 0), (_, _) => moved, new FileMover());

        Assert.Equal(HookStatus.ExeMissing, relocated.CheckStatus(paths, RunMode.Dev));
    }

    [Fact]
    public void CheckStatus_CoversEveryR11State()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, string exe) = Create(temp);
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(paths, RunMode.Dev));

        WriteSettings(paths, NoHooks);
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(paths, RunMode.Dev));

        // Partial: drop one group by hand.
        JsonObject root = JsonNode.Parse(File.ReadAllText(paths.ClaudeSettings))!.AsObject();
        root["hooks"]!.AsObject().Remove("SubagentStop");
        File.WriteAllText(paths.ClaudeSettings, root.ToJsonString());
        Assert.Equal(HookStatus.Partial, installer.CheckStatus(paths, RunMode.Dev));
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);

        // Disabled.
        root = JsonNode.Parse(File.ReadAllText(paths.ClaudeSettings))!.AsObject();
        root["disableAllHooks"] = true;
        File.WriteAllText(paths.ClaudeSettings, root.ToJsonString());
        Assert.Equal(HookStatus.Disabled, installer.CheckStatus(paths, RunMode.Dev));
        root.Remove("disableAllHooks");
        File.WriteAllText(paths.ClaudeSettings, root.ToJsonString());
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(paths, RunMode.Dev));

        // Exe missing.
        File.Delete(exe);
        Assert.Equal(HookStatus.ExeMissing, installer.CheckStatus(paths, RunMode.Dev));
        File.WriteAllBytes(exe, new byte[] { 0x4D, 0x5A });

        // Events dir unwritable: a file sits where the directory should be.
        Directory.Delete(paths.EventsDir, recursive: true);
        File.WriteAllText(paths.EventsDir, "not a directory");
        Assert.Equal(HookStatus.EventsDirUnwritable, installer.CheckStatus(paths, RunMode.Dev));
        File.Delete(paths.EventsDir);
        Assert.Equal(HookStatus.Ok, installer.CheckStatus(paths, RunMode.Dev));

        // Self test failure: the exe is not a hook writer.
        Assert.False(installer.SelfTest(paths, RunMode.Dev, TimeSpan.FromSeconds(3)));
        Assert.Equal(HookStatus.SelftestFailed, installer.CheckStatus(paths, RunMode.Dev));

        // Settings unreadable.
        File.WriteAllText(paths.ClaudeSettings, "{ // comment\n}");
        Assert.Equal(HookStatus.SettingsUnreadable, installer.CheckStatus(paths, RunMode.Dev));
    }

    [Fact]
    public void EightGroupInstall_IsPartial_AndReinstallMakesItOk_TA16_12()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        JsonObject root = JsonNode.Parse(File.ReadAllText(paths.ClaudeSettings))!.AsObject();
        root["hooks"]!.AsObject().Remove("SessionStart");
        root["hooks"]!.AsObject().Remove("StopFailure");
        File.WriteAllText(paths.ClaudeSettings, root.ToJsonString());
        Assert.Equal(HookStatus.Partial, installer.CheckStatus(paths, RunMode.Dev));

        Assert.True(installer.Install(paths, RunMode.Dev).Ok);

        Assert.Equal(HookStatus.Ok, installer.CheckStatus(paths, RunMode.Dev));
        Assert.Equal(10, CountMarked(paths.ClaudeSettings));
    }

    [Fact]
    public void NotInstalled_AndBroken_AreSplitByTheMarkedEntries_R49()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        string statePath = Path.Combine(paths.AppDataDir, HookInstaller.InstallStateFileName);

        // Unreadable settings with no install record is "not installed".
        WriteSettings(paths, "{ broken");
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(paths, RunMode.Dev));

        // Marked entries without a record are broken, not missing.
        WriteSettings(paths, "{}");
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        string installed = File.ReadAllText(paths.ClaudeSettings);
        File.Delete(statePath);
        Assert.Equal(HookStatus.Partial, installer.CheckStatus(paths, RunMode.Dev));

        // A record with no marked entry is "not installed", even with disableAllHooks.
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        File.WriteAllText(paths.ClaudeSettings, "{\"disableAllHooks\":true}");
        Assert.Equal(HookStatus.NotInstalled, installer.CheckStatus(paths, RunMode.Dev));

        Assert.False(HookInstaller.IsBroken(HookStatus.Ok));
        Assert.False(HookInstaller.IsBroken(HookStatus.NotInstalled));
        Assert.True(HookInstaller.IsBroken(HookStatus.Partial));
        Assert.True(HookInstaller.IsBroken(HookStatus.SelftestFailed));
    }

    [Fact]
    public void Uninstall_RemovesOnlyAppEntries_AndInstallState()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, string exe) = Create(temp);
        WriteSettings(paths, OtherHookSameEvent);
        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        string statePath = Path.Combine(paths.AppDataDir, HookInstaller.InstallStateFileName);
        JsonObject state = JsonNode.Parse(File.ReadAllText(statePath))!.AsObject();
        Assert.Equal("agentview-v1", (string?)state["marker"]);
        Assert.Equal(exe.Replace('\\', '/'), (string?)state["hook_cmd_path"]);
        Assert.Equal(Now, (long)state["installed_at_ms"]!);
        Assert.Equal(10, state["events"]!.AsArray().Count);

        Assert.True(installer.Uninstall(paths).Ok);

        Assert.False(File.Exists(statePath));
        Assert.Equal(0, CountMarked(paths.ClaudeSettings));
        Assert.Contains("notify-send done", File.ReadAllText(paths.ClaudeSettings), StringComparison.Ordinal);
        Assert.True(installer.Uninstall(paths).Ok);
    }

    [Fact]
    public void Install_IntoMissingSettings_CreatesFileWithoutBackup()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);

        InstallResult result = installer.Install(paths, RunMode.Dev);

        Assert.True(result.Ok);
        Assert.Null(result.BackupPath);
        Assert.Equal(10, CountMarked(paths.ClaudeSettings));
    }

    [Fact]
    public void ConcurrentWriteBetweenReadAndWrite_IsRetried_UpToThreeTimes()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp);
        WriteSettings(paths, NoHooks);
        int changes = 0;
        installer.BeforeWriteCheck = attempt =>
        {
            if (attempt == 1)
            {
                changes++;
                File.WriteAllText(paths.ClaudeSettings, NoHooks.Replace("opus", "sonnet", StringComparison.Ordinal));
                File.SetLastWriteTimeUtc(paths.ClaudeSettings, new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc));
            }
        };

        Assert.True(installer.Install(paths, RunMode.Dev).Ok);
        Assert.Equal(1, changes);
        Assert.Contains("sonnet", File.ReadAllText(paths.ClaudeSettings), StringComparison.Ordinal);

        long tick = 0;
        installer.BeforeWriteCheck = _ => File.SetLastWriteTimeUtc(paths.ClaudeSettings, new DateTime(2026, 3, 3, 0, 0, 0, DateTimeKind.Utc).AddMinutes(++tick));
        InstallResult failed = installer.Install(paths, RunMode.Dev);
        Assert.False(failed.Ok);
        Assert.Equal("install.settings_changed", failed.ReasonKey);
    }

    [Fact]
    public void BuildCommand_IsQuotedForwardSlashPathWithMarker()
    {
        Assert.Equal("\"C:/Program Files/av/hook/agentview-hook.exe\" --av-hook agentview-v1 --event Notification --kind idle_prompt",
            HookInstaller.FormatCommand(@"C:\Program Files\av\hook\agentview-hook.exe", "Notification", "idle_prompt"));

        using var temp = new TempDirectory();
        string command = HookInstaller.BuildCommand(TestSupport.PathsIn(temp), RunMode.Release, "Stop", null);
        Assert.Equal("\"" + Path.Combine(AppContext.BaseDirectory, "hook", "agentview-hook.exe").Replace('\\', '/') + "\" --av-hook agentview-v1 --event Stop", command);
    }

    [Fact]
    public void SelfTest_WithRealHookExe_WritesLineInTempEvents()
    {
        using var temp = new TempDirectory();
        (HookInstaller installer, Paths paths, _) = Create(temp, TestSupport.HookExe());

        Assert.True(installer.SelfTest(paths, RunMode.Dev, TimeSpan.FromSeconds(10)));

        string line = Assert.Single(TestSupport.EventLines(temp.Combine("local")));
        Assert.Contains("\"sid\":\"selftest\"", line, StringComparison.Ordinal);
        Assert.Contains("\"ev\":\"AgentviewSelfTest\"", line, StringComparison.Ordinal);
    }

    private static JsonObject StripApp(JsonObject root)
    {
        if (root["hooks"] is JsonObject hooks)
        {
            foreach (string ev in hooks.Select(p => p.Key).ToList())
            {
                JsonArray groups = hooks[ev]!.AsArray();
                for (int i = groups.Count - 1; i >= 0; i--)
                {
                    if (groups[i]!.ToJsonString().Contains("agentview-v1", StringComparison.Ordinal))
                    {
                        groups.RemoveAt(i);
                    }
                }

                if (groups.Count == 0)
                {
                    hooks.Remove(ev);
                }
            }

            if (hooks.Count == 0)
            {
                root.Remove("hooks");
            }
        }

        return root;
    }
}
