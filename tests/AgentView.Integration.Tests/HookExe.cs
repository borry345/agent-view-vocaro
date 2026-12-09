using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace AgentView.Integration.Tests;

/// <summary>
/// Private copy of the built hook exe (src/AgentView.Hook/bin/Debug/net8.0, sidecars included) under the test output's
/// private-exe/&lt;guid&gt; folder. Tests never run the shared build output: a concurrent build rewrites it mid-run (RUN_LOG
/// 2026-11-09). A copy is accepted only when the source stamp (name, length, mtime of every sidecar) is the same before and
/// after copying; otherwise the next attempt waits for a change signal from the build folder (bounded) and copies again.
/// </summary>
internal static class HookExe
{
    /// <summary>File name of the hook exe (HookInstaller.HookExeName).</summary>
    public const string FileName = "agentview-hook.exe";

    private const int MaxAttempts = 5;
    private static readonly TimeSpan ChangeWait = TimeSpan.FromSeconds(15);
    private static readonly Lazy<string> Copy = new(MakeCopy);

    /// <summary>Folder holding the private copy (used as AGENTVIEW_HOOK_DIR).</summary>
    public static string Directory => Path.GetDirectoryName(Copy.Value)!;

    /// <summary>Runs exe with args and stdin bytes, LOCALAPPDATA set to localAppData; waits up to timeout for the exit.</summary>
    public static int Run(string exe, IReadOnlyList<string> args, byte[] stdin, string localAppData, TimeSpan timeout)
    {
        var info = new ProcessStartInfo(exe)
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

        info.Environment["LOCALAPPDATA"] = localAppData;
        using Process process = Process.Start(info) ?? throw new InvalidOperationException("The hook process did not start.");
        process.StandardInput.BaseStream.Write(stdin, 0, stdin.Length);
        process.StandardInput.Close();
        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            process.Kill();
            throw new TimeoutException("The hook process did not exit within " + timeout + ".");
        }

        process.WaitForExit();
        return process.ExitCode;
    }

    private static string MakeCopy()
    {
        string sourceDir = Path.Combine(RepoRoot(), "src", "AgentView.Hook", "bin", "Debug", "net8.0");
        string baseName = Path.GetFileNameWithoutExtension(FileName);
        var rejected = new List<string>();
        using var changed = new AutoResetEvent(false);
        using var watcher = new FileSystemWatcher(sourceDir, baseName + ".*");
        watcher.Changed += (_, _) => changed.Set();
        watcher.Created += (_, _) => changed.Set();
        watcher.Deleted += (_, _) => changed.Set();
        watcher.Renamed += (_, _) => changed.Set();
        watcher.EnableRaisingEvents = true;
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (attempt > 1)
            {
                rejected.Add("wait: " + (changed.WaitOne(ChangeWait) ? "build output changed" : "no change within " + ChangeWait));
            }

            if (!File.Exists(Path.Combine(sourceDir, FileName)))
            {
                rejected.Add("attempt " + attempt + ": " + FileName + " missing (build src/AgentView.Hook first)");
                continue;
            }

            string before = Stamp(sourceDir, baseName);
            string target = Path.Combine(AppContext.BaseDirectory, "private-exe", Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(target);
            try
            {
                foreach (string file in System.IO.Directory.EnumerateFiles(sourceDir, baseName + ".*"))
                {
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
                }
            }
            catch (IOException ex)
            {
                rejected.Add("attempt " + attempt + ": copy failed (" + ex.Message + ")");
                continue;
            }

            if (before != Stamp(sourceDir, baseName) || !File.Exists(Path.Combine(target, baseName + ".dll")))
            {
                rejected.Add("attempt " + attempt + ": build output changed or incomplete during copy");
                continue;
            }

            AppDomain.CurrentDomain.ProcessExit += (_, _) => TryDelete(target);
            return Path.Combine(target, FileName);
        }

        throw new InvalidOperationException("No usable private copy of the hook exe: " + string.Join(" | ", rejected));
    }

    private static string Stamp(string dir, string baseName) =>
        string.Join(";", System.IO.Directory.EnumerateFiles(dir, baseName + ".*")
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .Select(p =>
            {
                var info = new FileInfo(p);
                return info.Name + ":" + info.Length + ":" + info.LastWriteTimeUtc.Ticks;
            }));

    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AgentView.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("AgentView.sln not found above the test output folder.");
    }

    private static void TryDelete(string dir)
    {
        try
        {
            System.IO.Directory.Delete(dir, recursive: true);
        }
        catch (IOException)
        {
            // Leftovers have unique names and do not affect later runs.
        }
        catch (UnauthorizedAccessException)
        {
            // Same as above.
        }
    }
}
