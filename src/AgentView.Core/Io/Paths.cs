using System.IO;
using System;

namespace AgentView.Core.Io;

/// <summary>Single source of path rules. Environment variables are injected (production: Environment.GetEnvironmentVariable).</summary>
public sealed class Paths
{
    private Paths(string claudeRoot, string appDataDir, string localAppDataDir)
    {
        ClaudeRoot = claudeRoot;
        ProjectsDir = Path.Combine(claudeRoot, "projects");
        ClaudeSettings = Path.Combine(claudeRoot, "settings.json");
        AppDataDir = appDataDir;
        LocalAppDataDir = localAppDataDir;
        EventsDir = Path.Combine(localAppDataDir, "events");
        SavePath = Path.Combine(appDataDir, "save.json");
        DataOverrideDir = Path.Combine(appDataDir, "data");
        ChroniclePath = Path.Combine(appDataDir, "chronicle.jsonl");
        LogDir = Path.Combine(localAppDataDir, "logs");
    }

    /// <summary>Claude Code root (~/.claude).</summary>
    public string ClaudeRoot { get; }

    /// <summary>Transcript root (~/.claude/projects).</summary>
    public string ProjectsDir { get; }

    /// <summary>Claude Code user settings file.</summary>
    public string ClaudeSettings { get; }

    /// <summary>%APPDATA%/agentview.</summary>
    public string AppDataDir { get; }

    /// <summary>%LOCALAPPDATA%/agentview.</summary>
    public string LocalAppDataDir { get; }

    /// <summary>Hook event files directory.</summary>
    public string EventsDir { get; }

    /// <summary>save.json path.</summary>
    public string SavePath { get; }

    /// <summary>User data override directory.</summary>
    public string DataOverrideDir { get; }

    /// <summary>Chronicle log path.</summary>
    public string ChroniclePath { get; }

    /// <summary>Application log directory.</summary>
    public string LogDir { get; }

    /// <summary>Resolves all paths from APPDATA, LOCALAPPDATA and USERPROFILE, falling back to Environment.GetFolderPath.</summary>
    public static Paths Resolve(Func<string, string?> getEnv)
    {
        ArgumentNullException.ThrowIfNull(getEnv);
        string userProfile = Read(getEnv, "USERPROFILE", Environment.SpecialFolder.UserProfile);
        string appData = Read(getEnv, "APPDATA", Environment.SpecialFolder.ApplicationData);
        string localAppData = Read(getEnv, "LOCALAPPDATA", Environment.SpecialFolder.LocalApplicationData);

        // C10: a configurable Claude root (CLAUDE_CONFIG_DIR) is out of scope; only the default ~/.claude is supported.
        // A future branch would go here, before the default below.
        string claudeRoot = Path.Combine(userProfile, ".claude");

        return new Paths(claudeRoot, Path.Combine(appData, "agentview"), Path.Combine(localAppData, "agentview"));
    }

    private static string Read(Func<string, string?> getEnv, string name, Environment.SpecialFolder fallback)
    {
        string? value = getEnv(name);
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        string folder = Environment.GetFolderPath(fallback);
        if (string.IsNullOrEmpty(folder))
        {
            throw new InvalidOperationException("Cannot resolve the folder for " + name + ".");
        }

        return folder;
    }
}
