using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AgentView.Core.Types;

namespace AgentView.Ingest.Tests;

/// <summary>
/// In-memory IFileProbe with call counters (TA1-11, TA17-1, TA17-4). Every file or child change bumps the mtime from a
/// private counter, so behaviour never depends on real clock resolution.
/// </summary>
internal sealed class FakeFileProbe : IFileProbe
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _fileMtimes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _dirs = new(StringComparer.OrdinalIgnoreCase);
    private long _clockNs;
    private int _calls;

    /// <summary>Creates an empty file system whose mtimes start at baseMs (default TestSupport.Day0Ms).</summary>
    public FakeFileProbe(long baseMs = TestSupport.Day0Ms)
    {
        _clockNs = baseMs * 1_000_000;
    }

    public int StatCalls { get; private set; }

    public int OpenReadCalls { get; private set; }

    public int DirMtimeCalls { get; private set; }

    /// <summary>Total calls of every member (read with Volatile semantics through the property).</summary>
    public int TotalCalls => System.Threading.Volatile.Read(ref _calls);

    /// <summary>When set, TryDelete returns false for matching paths (simulates a file held open by the hook).</summary>
    public Func<string, bool>? FailDelete { get; set; }

    /// <summary>Invoked at the start of every call (lets a test block the worker inside a poll).</summary>
    public Action? OnCall { get; set; }

    /// <summary>Optional mtime step override: next file/dir change uses this mtime in ms since epoch.</summary>
    public long? NextMtimeMs { get; set; }

    public void Write(string path, string text) => Write(path, Encoding.UTF8.GetBytes(text));

    public void Write(string path, byte[] bytes)
    {
        string full = Norm(path);
        bool existed = _files.ContainsKey(full);
        EnsureDir(Path.GetDirectoryName(full)!);
        _files[full] = bytes;
        _fileMtimes[full] = NextNs();
        if (!existed)
        {
            _dirs[Path.GetDirectoryName(full)!] = NextNs();
        }
    }

    public void Append(string path, string text)
    {
        string full = Norm(path);
        byte[] add = Encoding.UTF8.GetBytes(text);
        byte[] old = _files.TryGetValue(full, out byte[]? existing) ? existing : Array.Empty<byte>();
        Write(full, old.Concat(add).ToArray());
    }

    public void MakeDir(string dir) => EnsureDir(Norm(dir));

    public bool Exists(string path) => _files.ContainsKey(Norm(path));

    public FileStat? Stat(string path)
    {
        Count();
        StatCalls++;
        string full = Norm(path);
        return _files.TryGetValue(full, out byte[]? bytes) ? new FileStat(bytes.Length, _fileMtimes[full]) : null;
    }

    public long? DirMtimeNs(string dir)
    {
        Count();
        DirMtimeCalls++;
        return _dirs.TryGetValue(Norm(dir), out long mtime) ? mtime : null;
    }

    public IEnumerable<string> EnumerateFiles(string dir, string pattern)
    {
        Count();
        string full = Norm(dir);
        Regex glob = Glob(pattern);
        return _files.Keys.Where(p => string.Equals(Path.GetDirectoryName(p), full, StringComparison.OrdinalIgnoreCase)
                                      && glob.IsMatch(Path.GetFileName(p)))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
    }

    public IEnumerable<string> EnumerateDirectories(string dir)
    {
        Count();
        string full = Norm(dir);
        return _dirs.Keys.Where(d => string.Equals(Path.GetDirectoryName(d), full, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d, StringComparer.Ordinal).ToList();
    }

    public Stream OpenRead(string path)
    {
        Count();
        OpenReadCalls++;
        string full = Norm(path);
        if (!_files.TryGetValue(full, out byte[]? bytes))
        {
            throw new FileNotFoundException("fake file missing", path);
        }

        return new MemoryStream(bytes.ToArray(), writable: false);
    }

    public bool TryDelete(string path)
    {
        Count();
        string full = Norm(path);
        if (FailDelete?.Invoke(full) == true)
        {
            return false;
        }

        if (_files.Remove(full))
        {
            _fileMtimes.Remove(full);
            _dirs[Path.GetDirectoryName(full)!] = NextNs();
        }

        return true;
    }

    private static string Norm(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static Regex Glob(string pattern) =>
        new("^" + Regex.Escape(pattern).Replace("\\*", ".*", StringComparison.Ordinal) + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private void Count()
    {
        System.Threading.Interlocked.Increment(ref _calls);
        OnCall?.Invoke();
    }

    private void EnsureDir(string dir)
    {
        if (_dirs.ContainsKey(dir))
        {
            return;
        }

        string? parent = Path.GetDirectoryName(dir);
        if (parent is not null && !string.Equals(parent, dir, StringComparison.OrdinalIgnoreCase))
        {
            EnsureDir(parent);
            _dirs[parent] = NextNs();
        }

        _dirs[dir] = NextNs();
    }

    private long NextNs()
    {
        if (NextMtimeMs is long ms)
        {
            _clockNs = Math.Max(_clockNs + 1, ms * 1_000_000);
            return _clockNs;
        }

        _clockNs += 1_000;
        return _clockNs;
    }
}
