using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using AgentView.TestKit;
using Xunit;
using Xunit.Abstractions;

namespace AgentView.Ingest.Tests;

/// <summary>
/// M1: concurrent appends from separate processes to one file. Plan 1 (production AppendWriter) must produce no torn,
/// interleaved or lost lines; the two FileStream comparison writers run through the same harness and are reported only.
/// </summary>
public sealed class AppendConcurrencyTests
{
    private const int Processes = 8;
    private const int LinesPerProcess = 200;
    private const int LineBytes = 1000;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(120);
    private readonly ITestOutputHelper _output;

    public AppendConcurrencyTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Plan1_EightProcessesTimes200Lines_NoTornOrLostLines_M1()
    {
        Result result = Measure("plan1");

        Assert.Equal(0, result.WriteFailures);
        Assert.Equal(0, result.Broken);
        Assert.Equal(0, result.Missing);
        Assert.Equal(0, result.Duplicates);
        Assert.Equal(Processes * LinesPerProcess, result.Valid);
    }

    [Fact]
    public void ComparisonWriters_SameHarness_ReportedOnly_M1()
    {
        foreach (string mode in new[] { "handle-stream", "file-append" })
        {
            Result result = Measure(mode);
            Assert.True(result.Valid + result.Broken + result.Missing > 0, mode + " produced no measurement");
        }
    }

    [Fact]
    public void RealHookExe_EightParallelWorkers_AllLinesIntact_M1()
    {
        const int PerWorker = 5;
        using var temp = new TempDirectory();
        string local = temp.Combine("local");
        string exe = TestSupport.HookExe();
        var runs = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, Processes, new ParallelOptions { MaxDegreeOfParallelism = Processes }, worker =>
        {
            for (int i = 0; i < PerWorker; i++)
            {
                string stdin = "{\"session_id\":\"w" + worker + "-" + i + "\",\"cwd\":\"" + new string('c', 900) + "\"}";
                ProcessResult run = TestSupport.RunProcess(exe, new[] { "--av-hook", "agentview-v1", "--event", "PostToolUse" },
                    Encoding.UTF8.GetBytes(stdin), local, Deadline);
                if (!run.Clean)
                {
                    runs.Add("w" + worker + "-" + i + ": " + run.Describe());
                }
            }
        });

        // A child that failed to start would also show up as a missing line; report it as the cause instead.
        Assert.True(runs.IsEmpty, string.Join(" | ", runs));

        string[] lines = TestSupport.EventLines(local);
        var sids = lines.Select(l => EventRecordParser.Parse(Encoding.UTF8.GetBytes(l))?.Sid).ToList();
        _output.WriteLine("M1 hook-exe workers=" + Processes + " perWorker=" + PerWorker + " lines=" + lines.Length +
                          " parsed=" + sids.Count(s => s is not null) + " distinct=" + sids.Where(s => s is not null).Distinct().Count());
        Assert.Equal(Processes * PerWorker, lines.Length);
        Assert.DoesNotContain(null, sids);
        Assert.Equal(Processes * PerWorker, sids.Distinct().Count());
    }

    private Result Measure(string mode)
    {
        using var temp = new TempDirectory();
        string path = temp.Combine("m1-" + mode + ".jsonl");
        string exe = TestSupport.AppendBenchExe();
        var processes = new List<Process>();
        var outputs = new List<(Task<string> Stdout, Task<string> Stderr)>();
        try
        {
            for (int p = 0; p < Processes; p++)
            {
                var start = new ProcessStartInfo(exe)
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                foreach (string arg in new[] { mode, path, LinesPerProcess.ToString(CultureInfo.InvariantCulture), "p" + p, LineBytes.ToString(CultureInfo.InvariantCulture) })
                {
                    start.ArgumentList.Add(arg);
                }

                Process started = Process.Start(start) ?? throw new InvalidOperationException("Process.Start returned null");
                processes.Add(started);
                outputs.Add((started.StandardOutput.ReadToEndAsync(), started.StandardError.ReadToEndAsync()));
            }

            // Start gate: every process is already running, release them together to maximise overlap.
            foreach (Process process in processes)
            {
                process.StandardInput.WriteLine("go");
                process.StandardInput.Flush();
            }

            int failures = 0;
            for (int p = 0; p < processes.Count; p++)
            {
                Process process = processes[p];
                bool exited = process.WaitForExit(Deadline);
                if (!exited)
                {
                    process.Kill(entireProcessTree: true);
                }

                // Exit (or kill) closes the pipes, so both reads complete.
                process.WaitForExit();
                string stdout = outputs[p].Stdout.GetAwaiter().GetResult();
                string stderr = outputs[p].Stderr.GetAwaiter().GetResult();
                string diagnostic = "bench p" + p + " mode=" + mode + " exited=" + exited + " exit=" + process.ExitCode +
                                    " stdout=[" + stdout + "] stderr=[" + stderr + "]";
                Assert.True(exited && process.ExitCode == 0, diagnostic);
                Assert.True(int.TryParse(stdout.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int failed), diagnostic);
                failures += failed;
            }

            Result result = Analyze(path, failures);
            _output.WriteLine("M1 mode=" + mode + " processes=" + Processes + " linesPerProcess=" + LinesPerProcess + " lineBytes=" + LineBytes +
                              " fileBytes=" + result.FileBytes + " expectedBytes=" + (Processes * LinesPerProcess * LineBytes) +
                              " valid=" + result.Valid + " broken=" + result.Broken + " missing=" + result.Missing +
                              " duplicates=" + result.Duplicates + " writeFailures=" + result.WriteFailures);
            return result;
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static Result Analyze(string path, int failures)
    {
        byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : Array.Empty<byte>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int valid = 0;
        int broken = 0;
        int duplicates = 0;
        foreach (string line in Encoding.UTF8.GetString(bytes).Split('\n'))
        {
            if (line.Length == 0)
            {
                continue;
            }

            string? key = KeyOf(line);
            if (key is null || Encoding.UTF8.GetByteCount(line) + 1 != LineBytes)
            {
                broken++;
            }
            else if (!seen.Add(key))
            {
                duplicates++;
            }
            else
            {
                valid++;
            }
        }

        return new Result(bytes.Length, valid, broken, (Processes * LinesPerProcess) - valid, duplicates, failures);
    }

    private static string? KeyOf(string line)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            return doc.RootElement.GetProperty("p").GetString() + "/" + doc.RootElement.GetProperty("i").GetInt32().ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private sealed record Result(long FileBytes, int Valid, int Broken, int Missing, int Duplicates, int WriteFailures);
}
