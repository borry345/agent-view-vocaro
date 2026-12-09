using System;
using System.Collections.Generic;
using System.IO;
using AgentView.Core.Io;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class PathsTests
{
    private static readonly string AppData = Path.Combine("X:", "u", "AppData", "Roaming");
    private static readonly string LocalAppData = Path.Combine("X:", "u", "AppData", "Local");
    private static readonly string Profile = Path.Combine("X:", "u");

    private static Func<string, string?> Env(Dictionary<string, string> values) =>
        name => values.TryGetValue(name, out string? v) ? v : null;

    [Fact]
    public void Resolve_UsesInjectedEnvironment()
    {
        var env = new Dictionary<string, string> { ["APPDATA"] = AppData, ["LOCALAPPDATA"] = LocalAppData, ["USERPROFILE"] = Profile };
        Paths paths = Paths.Resolve(Env(env));

        Assert.Equal(Path.Combine(Profile, ".claude"), paths.ClaudeRoot);
        Assert.Equal(Path.Combine(Profile, ".claude", "projects"), paths.ProjectsDir);
        Assert.Equal(Path.Combine(Profile, ".claude", "settings.json"), paths.ClaudeSettings);
        Assert.Equal(Path.Combine(AppData, "agentview"), paths.AppDataDir);
        Assert.Equal(Path.Combine(LocalAppData, "agentview"), paths.LocalAppDataDir);
        Assert.Equal(Path.Combine(LocalAppData, "agentview", "events"), paths.EventsDir);
        Assert.Equal(Path.Combine(AppData, "agentview", "save.json"), paths.SavePath);
        Assert.Equal(Path.Combine(AppData, "agentview", "data"), paths.DataOverrideDir);
        Assert.Equal(Path.Combine(AppData, "agentview", "chronicle.jsonl"), paths.ChroniclePath);
        Assert.Equal(Path.Combine(LocalAppData, "agentview", "logs"), paths.LogDir);
    }

    [Fact]
    public void Resolve_IgnoresClaudeConfigDir_C10()
    {
        var env = new Dictionary<string, string>
        {
            ["APPDATA"] = AppData, ["LOCALAPPDATA"] = LocalAppData, ["USERPROFILE"] = Profile,
            ["CLAUDE_CONFIG_DIR"] = Path.Combine("Y:", "elsewhere"),
        };
        Assert.Equal(Path.Combine(Profile, ".claude"), Paths.Resolve(Env(env)).ClaudeRoot);
    }

    [Fact]
    public void Resolve_MissingOrBlankVariables_FallBackToKnownFolders()
    {
        var env = new Dictionary<string, string> { ["APPDATA"] = "  " };
        Paths paths = Paths.Resolve(Env(env));
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "agentview"), paths.AppDataDir);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "agentview"), paths.LocalAppDataDir);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude"), paths.ClaudeRoot);
    }

    [Fact]
    public void Resolve_NullDelegate_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Paths.Resolve(null!));
    }
}
