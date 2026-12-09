using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace AgentView.Ingest.Tests;

/// <summary>
/// Copies a built exe and its sidecar files (same base name: .dll, .runtimeconfig.json, .deps.json, .pdb) into a private
/// folder per test run (under the test output folder, the same kind of location the build output itself runs from). The shared build output can be rewritten by a concurrent build of the solution while tests run;
/// the private copy is immutable once taken. A copy is accepted only when the source did not change while it was copied
/// and a smoke run of the copy exits cleanly; otherwise the reasons are collected and reported.
/// </summary>
internal static class ExeCopies
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan ChangeWait = TimeSpan.FromSeconds(30);
    private static readonly List<string> Created = new();

    static ExeCopies()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteAll();
    }

    /// <summary>Returns the path of a verified private copy of sourceExe.</summary>
    public static string Copy(string sourceExe, Func<string, ProcessResult> smoke)
    {
        string sourceDir = Path.GetDirectoryName(Path.GetFullPath(sourceExe))!;
        string baseName = Path.GetFileNameWithoutExtension(sourceExe);
        var rejected = new List<string>();
        // Signal based waiting: any write in the build output since the last attempt wakes the next one. The wait is
        // bounded so a source that never settles still ends in a diagnostic instead of hanging.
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
                bool woke = changed.WaitOne(ChangeWait);
                rejected.Add("  wait: " + (woke ? "build output changed" : "no change within " + ChangeWait));
            }

            if (!File.Exists(sourceExe))
            {
                rejected.Add("attempt " + attempt + ": source exe missing (build in progress?)");
                continue;
            }

            string before = Stamp(sourceDir, baseName);
            string target = Path.Combine(AppContext.BaseDirectory, "private-exe", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(target);
            lock (Created)
            {
                Created.Add(target);
            }

            try
            {
                foreach (string file in Sidecars(sourceDir, baseName))
                {
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
                }
            }
            catch (IOException ex)
            {
                rejected.Add("attempt " + attempt + ": copy failed (" + ex.Message + ")");
                continue;
            }

            string after = Stamp(sourceDir, baseName);
            if (before != after || !File.Exists(Path.Combine(target, Path.GetFileName(sourceExe))) || IncompleteFrameworkDependent(target, baseName))
            {
                rejected.Add("attempt " + attempt + ": build output changed or incomplete during copy");
                continue;
            }

            string copy = Path.Combine(target, Path.GetFileName(sourceExe));
            ProcessResult result;
            try
            {
                result = smoke(copy);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or TimeoutException)
            {
                rejected.Add("attempt " + attempt + ": smoke run threw " + ex.GetType().Name + ": " + ex.Message);
                continue;
            }

            if (!result.Clean)
            {
                rejected.Add("attempt " + attempt + ": smoke run " + result.Describe());
                continue;
            }

            return copy;
        }

        throw new InvalidOperationException("No usable private copy of " + sourceExe + " after " + MaxAttempts + " attempts: " +
                                            string.Join(" | ", rejected));
    }

    private static IEnumerable<string> Sidecars(string dir, string baseName) =>
        Directory.EnumerateFiles(dir, baseName + ".*").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();

    private static string Stamp(string dir, string baseName) =>
        string.Join(";", Sidecars(dir, baseName).Select(p =>
        {
            var info = new FileInfo(p);
            return info.Name + ":" + info.Length + ":" + info.LastWriteTimeUtc.Ticks;
        }));

    private static bool IncompleteFrameworkDependent(string dir, string baseName) =>
        File.Exists(Path.Combine(dir, baseName + ".runtimeconfig.json")) && !File.Exists(Path.Combine(dir, baseName + ".dll"));

    private static void DeleteAll()
    {
        lock (Created)
        {
            foreach (string dir in Created)
            {
                try
                {
                    Directory.Delete(dir, recursive: true);
                }
                catch (IOException)
                {
                    // Leftovers in %TEMP% are harmless (unique names).
                }
                catch (UnauthorizedAccessException)
                {
                    // Same as above.
                }
            }
        }
    }
}
