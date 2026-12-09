using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;
using Xunit.Abstractions;

namespace AgentView.Integration.Tests;

/// <summary>
/// M15 (TECH 6.2): File.Move(tmp, dst, overwrite: true) on the same NTFS volume, through the production path
/// (AtomicFile.Write -> FileMover.Move). (1) While a writer replaces dst N times with a valid JSON document of K bytes, a reader
/// that opens dst the way SaveStore and HookInstaller do (File.ReadAllBytes) never sees a missing file or a partial document.
/// (2) The exception types Move throws when dst is held open or read-only fall inside AtomicFile's retry condition
/// (IOException or UnauthorizedAccessException). Scale: AGENTVIEW_M15_ITER (default 500), AGENTVIEW_M15_BYTES (default 262144).
/// </summary>
public sealed class AtomicReplaceTests
{
    private const int DefaultIterations = 500;
    private const int DefaultBytes = 262_144;

    // Move attempts per replacement in the stress run (AtomicFile retries immediately, retryMs 0): bounded, never a sleep.
    private const int MoveAttempts = 10_000;

    private static readonly TimeSpan StressTimeout = TimeSpan.FromMinutes(20);

    private readonly ITestOutputHelper _output;

    public AtomicReplaceTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void M15_ReplaceWhileReading_NoMissingFileNoPartialDocument()
    {
        int iterations = EnvInt("AGENTVIEW_M15_ITER", DefaultIterations);
        int size = EnvInt("AGENTVIEW_M15_BYTES", DefaultBytes);
        using var temp = new TempDirectory();
        string dst = temp.Combine("save.json");
        var mover = new CountingMover();
        Assert.True(AtomicFile.Write(dst, Document(0, size), mover, MoveAttempts, 0));

        var stats = new ReaderStats();
        using var writerDone = new ManualResetEventSlim(false);
        int writeFailures = 0;
        var clock = Stopwatch.StartNew();
        Exception? threadError = null;
        var reader = new Thread(() => Guard(() => Read(dst, size, writerDone, stats), ref threadError)) { IsBackground = true };
        var writer = new Thread(() => Guard(() =>
        {
            try
            {
                for (int i = 1; i <= iterations; i++)
                {
                    if (!AtomicFile.Write(dst, Document(i, size), mover, MoveAttempts, 0))
                    {
                        writeFailures++;
                    }
                }
            }
            finally
            {
                writerDone.Set();
            }
        }, ref threadError)) { IsBackground = true };
        reader.Start();
        writer.Start();

        Assert.True(writer.Join(StressTimeout) && reader.Join(StressTimeout), "M15 stress did not finish within " + StressTimeout + ".");
        Assert.Null(threadError);
        clock.Stop();
        _output.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "M15 stress: iterations={0} bytes={1} elapsedMs={2} reads={3} parseFailures={4} sizeMismatches={5} notFound={6} " +
            "readerOpenErrors={7} readerOpenErrorTypes={13} maxReaderRetries={8} lastIndexSeen={9} writeFailures={10} moveConflicts={11} moveConflictTypes={12}",
            iterations, size, clock.ElapsedMilliseconds, stats.Reads, stats.ParseFailures, stats.SizeMismatches, stats.NotFound,
            stats.OpenErrors, stats.MaxConsecutiveRetries, stats.LastIndex, writeFailures, mover.Failures, mover.Types(),
            stats.OpenErrorTypes.Count == 0 ? "-" : string.Join(",", stats.OpenErrorTypes)));

        Assert.True(stats.Reads > 0, "The reader never read the file.");
        Assert.Equal(0, stats.ParseFailures);
        Assert.Equal(0, stats.SizeMismatches);
        Assert.Equal(0, stats.NotFound);
        Assert.Equal(0, writeFailures);
        Assert.Equal(iterations, Index(File.ReadAllBytes(dst)));
    }

    [Theory]
    [InlineData("share_none")]
    [InlineData("share_read")]
    [InlineData("read_only")]
    public void M15_MoveOntoBlockedTarget_ThrowsInsideAtomicFileRetryCondition(string situation)
    {
        using var temp = new TempDirectory();
        string dst = temp.Combine("save.json");
        string tmp = dst + ".tmp";
        File.WriteAllBytes(dst, Document(0, 64));
        File.WriteAllBytes(tmp, Document(1, 64));
        FileStream? holder = situation switch
        {
            "share_none" => new FileStream(dst, FileMode.Open, FileAccess.Read, FileShare.None),
            "share_read" => new FileStream(dst, FileMode.Open, FileAccess.Read, FileShare.Read),
            _ => null,
        };
        if (situation == "read_only")
        {
            File.SetAttributes(dst, FileAttributes.ReadOnly);
        }

        Exception? caught;
        try
        {
            caught = Record.Exception(() => new FileMover().Move(tmp, dst));
        }
        finally
        {
            holder?.Dispose();
            File.SetAttributes(dst, FileAttributes.Normal);
        }

        _output.WriteLine(situation + ": " + (caught is null
            ? "no exception"
            : caught.GetType().FullName + " HResult=0x" + caught.HResult.ToString("X8", CultureInfo.InvariantCulture) + " " + caught.Message));
        Assert.NotNull(caught);
        Assert.True(caught is IOException or UnauthorizedAccessException, caught.GetType().FullName);
        Assert.Equal(0, Index(File.ReadAllBytes(dst)));
        Assert.True(File.Exists(tmp));
    }

    // Runs a thread body and keeps its first exception for the test thread (an unhandled one would end the test host).
    private static void Guard(Action body, ref Exception? error)
    {
        try
        {
            body();
        }
        catch (Exception ex)
        {
            Interlocked.CompareExchange(ref error, ex, null);
        }
    }

    // Opens dst like SaveStore/HookInstaller (File.ReadAllBytes = FileShare.Read) until the writer is done, then once more.
    private static void Read(string dst, int size, ManualResetEventSlim writerDone, ReaderStats stats)
    {
        int consecutive = 0;
        bool last = false;
        while (!last)
        {
            last = writerDone.IsSet;
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(dst);
            }
            catch (FileNotFoundException)
            {
                stats.NotFound++;
                continue;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Opening during the replace can be refused; this is counted, not hidden, and the read is tried again.
                stats.OpenErrors++;
                string key = ex.GetType().Name + "/0x" + ex.HResult.ToString("X8", CultureInfo.InvariantCulture);
                stats.OpenErrorTypes[key] = stats.OpenErrorTypes.GetValueOrDefault(key) + 1;
                consecutive++;
                stats.MaxConsecutiveRetries = Math.Max(stats.MaxConsecutiveRetries, consecutive);
                last = false;
                continue;
            }

            consecutive = 0;
            stats.Reads++;
            if (bytes.Length != size)
            {
                stats.SizeMismatches++;
            }

            try
            {
                stats.LastIndex = Index(bytes);
            }
            catch (JsonException)
            {
                stats.ParseFailures++;
            }
        }
    }

    // {"i":n,"pad":"xxx…"} of exactly size bytes.
    private static byte[] Document(int index, int size)
    {
        string head = "{\"i\":" + index.ToString(CultureInfo.InvariantCulture) + ",\"pad\":\"";
        const string Tail = "\"}";
        int pad = size - head.Length - Tail.Length;
        if (pad < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "Document size too small.");
        }

        return Encoding.ASCII.GetBytes(head + new string('x', pad) + Tail);
    }

    private static int Index(byte[] bytes)
    {
        using JsonDocument doc = JsonDocument.Parse(bytes);
        return doc.RootElement.GetProperty("i").GetInt32();
    }

    private static int EnvInt(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0
            ? value
            : fallback;

    private sealed class ReaderStats
    {
        public int Reads { get; set; }

        public int ParseFailures { get; set; }

        public int SizeMismatches { get; set; }

        public int NotFound { get; set; }

        public int OpenErrors { get; set; }

        public int MaxConsecutiveRetries { get; set; }

        public Dictionary<string, int> OpenErrorTypes { get; } = new(StringComparer.Ordinal);

        public int LastIndex { get; set; }
    }

    // Production FileMover with a count of the exceptions AtomicFile retried (writer side of the reader/writer conflict).
    private sealed class CountingMover : IFileMover
    {
        private readonly FileMover _inner = new();
        private readonly Dictionary<string, int> _types = new(StringComparer.Ordinal);

        public int Failures { get; private set; }

        public void Move(string source, string destination)
        {
            try
            {
                _inner.Move(source, destination);
            }
            catch (Exception ex)
            {
                Failures++;
                string key = ex.GetType().Name + "/0x" + ex.HResult.ToString("X8", CultureInfo.InvariantCulture);
                _types[key] = _types.GetValueOrDefault(key) + 1;
                throw;
            }
        }

        public string Types() => _types.Count == 0 ? "-" : string.Join(",", _types);
    }
}
