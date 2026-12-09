using System;
using System.Collections.Generic;
using System.IO;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

// AppLog is process-wide static state; serial execution keeps every test deterministic.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace AgentView.Base.Tests;

/// <summary>Shared helpers for the base tests.</summary>
internal static class TestSupport
{
    /// <summary>2026-11-09T12:34:56Z in epoch ms.</summary>
    public const long FixedWallMs = 1_794_227_696_000;

    /// <summary>Walks up from the test output folder to the directory holding AgentView.sln.</summary>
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

    /// <summary>Paths rooted in a temp directory through injected environment variables.</summary>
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

    /// <summary>Built-in data set (no overrides).</summary>
    public static GameData Defaults()
    {
        using var temp = new TempDirectory();
        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(temp.Combine("no-overrides"));
        Assert.Empty(issues);
        return data;
    }
}
