using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AgentView.Core.Contracts;
using AgentView.Core.Logging;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>
/// Transcript poller (R3, R4, R12, F1 discovery). Cursor keys are sid based ("&lt;sid&gt;", "&lt;sid&gt;/a/&lt;aid&gt;", and
/// "&lt;sid&gt;@&lt;slug sha256 8&gt;" when one sid lives in several slug folders); paths stay in a memory cache and are never
/// exported or logged. Used by one thread at a time: the worker while live, the UI thread during catch-up (5.1).
/// </summary>
public sealed class TranscriptScanner : ITranscriptSource
{
    /// <summary>Default "active" window: off-duty threshold T (180 min) + 1 hour (F17).</summary>
    public const long DefaultActiveWindowMs = (180 + 60) * 60 * 1000L;


    private static readonly TokenWeights UnitWeights = new(1, 1, 1, 1);

    private readonly string _projectsDir;
    private readonly SeenIds _seen;
    private readonly IFileProbe _fs;
    private readonly TokenWeights _weights;
    private readonly long _activeWindowMs;
    private readonly Dictionary<string, FileCursor> _cursors;
    private readonly Dictionary<string, Tracked> _files = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long?> _dirMtimes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _slugsBySid = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _watched = new(StringComparer.Ordinal);
    private bool _dirty;

    /// <summary>
    /// Creates a scanner over projectsDir. cursors are copied (the caller's dictionary is never mutated). weights default to
    /// 1 for every key; activeWindowMs bounds which files a non-full poll stats.
    /// </summary>
    public TranscriptScanner(string projectsDir, IDictionary<string, FileCursor> cursors, SeenIds seen, IFileProbe fs,
                             TokenWeights? weights = null, long activeWindowMs = DefaultActiveWindowMs)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectsDir);
        ArgumentNullException.ThrowIfNull(cursors);
        ArgumentNullException.ThrowIfNull(seen);
        ArgumentNullException.ThrowIfNull(fs);
        _projectsDir = projectsDir;
        _cursors = new Dictionary<string, FileCursor>(cursors, StringComparer.Ordinal);
        _seen = seen;
        _fs = fs;
        _weights = weights ?? UnitWeights;
        _activeWindowMs = activeWindowMs;
    }

    /// <summary>Lines that were not JSON objects (counted, content never logged).</summary>
    public int BrokenLines { get; private set; }

    /// <summary>True when cursors or seen ids changed since the last ExportState.</summary>
    internal bool HasChanges => _dirty;

    /// <summary>Cursor keys currently tracked (diagnostics and tests; never contains paths).</summary>
    internal IReadOnlyCollection<string> CursorKeys => _cursors.Keys.ToList();

    /// <summary>Starts watching the main transcript of sid (first hook event of a session, F1 discovery (1)).</summary>
    public void WatchSession(string sid)
    {
        ArgumentException.ThrowIfNullOrEmpty(sid);
        _watched[sid] = long.MinValue;
        if (_files.Values.Any(f => f.Sid == sid && f.Aid is null))
        {
            return;
        }

        var found = new List<Candidate>();
        foreach (string slugDir in _fs.EnumerateDirectories(_projectsDir))
        {
            string path = Path.Combine(slugDir, sid + ".jsonl");
            if (_fs.Stat(path) is not null)
            {
                found.Add(new Candidate(sid, null, SlugOf(slugDir), path));
            }
        }

        Register(found);
    }

    /// <summary>Starts watching a sub-agent transcript (SubagentStart, F1 discovery (4)).</summary>
    public void WatchSubagent(string sid, string aid)
    {
        ArgumentException.ThrowIfNullOrEmpty(sid);
        ArgumentException.ThrowIfNullOrEmpty(aid);
        _watched[sid] = long.MinValue;
        if (_files.Values.Any(f => f.Sid == sid && f.Aid == aid))
        {
            return;
        }

        var found = new List<Candidate>();
        foreach (string slugDir in _fs.EnumerateDirectories(_projectsDir))
        {
            string path = Path.Combine(slugDir, sid, "subagents", "agent-" + aid + ".jsonl");
            if (_fs.Stat(path) is not null)
            {
                found.Add(new Candidate(sid, aid, SlugOf(slugDir), path));
            }
        }

        Register(found);
    }

    /// <summary>
    /// Reads deltas and signals after the cursors. fullWalk (catch-up, 30 s safety net) enumerates the whole projects tree
    /// and reads every known file; otherwise only changed directories are enumerated and only active, watched or new files
    /// are stat'ed. Ends by setting LastIngestMs to nowMs (the poll start) and expiring old ids.
    /// </summary>
    public ScanBatch Poll(long nowMs, bool fullWalk)
    {
        foreach (string sid in _watched.Keys.ToList())
        {
            if (_watched[sid] == long.MinValue)
            {
                _watched[sid] = nowMs;
            }
        }

        HashSet<string> fresh = fullWalk ? WalkAll() : WalkChanged(nowMs);
        var batch = new BatchBuilder();
        foreach (Tracked file in _files.Values.ToList())
        {
            if (fullWalk || fresh.Contains(file.Key) || IsActive(file, nowMs))
            {
                ReadFile(file, batch);
            }
        }

        _seen.LastIngestMs = nowMs;
        if (_seen.Expire() > 0)
        {
            _dirty = true;
        }

        return batch.Build();
    }

    /// <summary>
    /// Baseline (R5, onboarding): every transcript's cursor is set just after its last '\n'. Returns a copy of all cursors.
    /// </summary>
    public IReadOnlyDictionary<string, FileCursor> BaselineAll()
    {
        WalkAll();
        foreach (Tracked file in _files.Values.ToList())
        {
            FileStat? stat = _fs.Stat(file.Path);
            if (stat is null)
            {
                continue;
            }

            long end = LineReader.LastNewlineEnd(file.Path, _fs);
            _cursors[file.Key] = new FileCursor(end, stat.Length, stat.MtimeNs);
            file.LastChangeMs = stat.MtimeNs / 1_000_000;
        }

        _dirty = true;
        return new ReadOnlyDictionary<string, FileCursor>(new Dictionary<string, FileCursor>(_cursors, StringComparer.Ordinal));
    }

    /// <summary>Immutable copy of cursors, seen ids and LastIngestMs; clears HasChanges.</summary>
    public TranscriptState ExportState()
    {
        _dirty = false;
        return new TranscriptState(
            new ReadOnlyDictionary<string, FileCursor>(new Dictionary<string, FileCursor>(_cursors, StringComparer.Ordinal)),
            _seen.Snapshot(),
            _seen.LastIngestMs);
    }

    private static string SlugOf(string slugDir) => Path.GetFileName(Path.TrimEndingDirectorySeparator(slugDir));

    private static string Hash8(string slug)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(slug));
        return Convert.ToHexString(hash, 0, 4).ToLowerInvariant();
    }

    private static long MtimeMs(FileStat stat) => stat.MtimeNs / 1_000_000;

    private bool IsActive(Tracked file, long nowMs)
    {
        if (nowMs - file.LastChangeMs < _activeWindowMs)
        {
            return true;
        }

        return _watched.TryGetValue(file.Sid, out long since) && nowMs - since < _activeWindowMs;
    }

    private bool IsActiveSid(string sid, long nowMs) =>
        (_watched.TryGetValue(sid, out long since) && nowMs - since < _activeWindowMs)
        || _files.Values.Any(f => f.Sid == sid && f.Aid is null && nowMs - f.LastChangeMs < _activeWindowMs);

    private HashSet<string> WalkAll()
    {
        var found = new List<Candidate>();
        _dirMtimes[_projectsDir] = _fs.DirMtimeNs(_projectsDir);
        foreach (string slugDir in _fs.EnumerateDirectories(_projectsDir))
        {
            ScanSlug(slugDir, found, includeSubagents: true);
        }

        HashSet<string> fresh = Register(found);

        // A full walk sees every file, so cursors that match no file belong to deleted transcripts (F3).
        var live = new HashSet<string>(_files.Keys, StringComparer.Ordinal);
        foreach (string key in _cursors.Keys.Where(k => !live.Contains(k)).ToList())
        {
            _cursors.Remove(key);
            _dirty = true;
        }

        return fresh;
    }

    private HashSet<string> WalkChanged(long nowMs)
    {
        var found = new List<Candidate>();
        long? rootMtime = _fs.DirMtimeNs(_projectsDir);
        bool rootChanged = !_dirMtimes.TryGetValue(_projectsDir, out long? knownRoot) || knownRoot != rootMtime;
        _dirMtimes[_projectsDir] = rootMtime;
        var slugDirs = new List<string>();
        if (rootChanged)
        {
            slugDirs.AddRange(_fs.EnumerateDirectories(_projectsDir));
        }
        else
        {
            slugDirs.AddRange(_dirMtimes.Keys.Where(IsSlugDir));
        }

        foreach (string slugDir in slugDirs)
        {
            long? mtime = _fs.DirMtimeNs(slugDir);
            bool changed = !_dirMtimes.TryGetValue(slugDir, out long? known) || known != mtime;
            if (changed)
            {
                ScanSlug(slugDir, found, includeSubagents: !_dirMtimes.ContainsKey(slugDir));
            }

            // Sub-agent folders are stat'ed only for active sessions (3rd revision #13); the 30 s walk covers the rest.
            foreach (string sid in _files.Values.Where(f => f.Aid is null && SameDir(Path.GetDirectoryName(f.Path), slugDir))
                         .Select(f => f.Sid).Distinct(StringComparer.Ordinal).Where(s => IsActiveSid(s, nowMs)).ToList())
            {
                string subDir = Path.Combine(slugDir, sid, "subagents");
                long? subMtime = _fs.DirMtimeNs(subDir);
                bool subChanged = !_dirMtimes.TryGetValue(subDir, out long? knownSub) || knownSub != subMtime;
                _dirMtimes[subDir] = subMtime;
                if (subChanged && subMtime is not null)
                {
                    AddSubagents(subDir, sid, SlugOf(slugDir), found);
                }
            }
        }

        return Register(found);
    }

    private bool IsSlugDir(string dir) =>
        SameDir(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(dir)), _projectsDir);

    private static bool SameDir(string? a, string? b) =>
        a is not null && b is not null
        && string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    private void ScanSlug(string slugDir, List<Candidate> found, bool includeSubagents)
    {
        _dirMtimes[slugDir] = _fs.DirMtimeNs(slugDir);
        string slug = SlugOf(slugDir);
        foreach (string path in _fs.EnumerateFiles(slugDir, "*.jsonl"))
        {
            string sid = Path.GetFileNameWithoutExtension(path);
            if (sid.Length > 0)
            {
                found.Add(new Candidate(sid, null, slug, path));
            }
        }

        foreach (string sessionDir in _fs.EnumerateDirectories(slugDir))
        {
            string sid = SlugOf(sessionDir);
            string subDir = Path.Combine(sessionDir, "subagents");
            bool known = _dirMtimes.ContainsKey(subDir);
            if (includeSubagents || !known)
            {
                long? subMtime = _fs.DirMtimeNs(subDir);
                _dirMtimes[subDir] = subMtime;
                if (subMtime is not null)
                {
                    AddSubagents(subDir, sid, slug, found);
                }
            }
        }
    }

    private void AddSubagents(string subDir, string sid, string slug, List<Candidate> found)
    {
        foreach (string path in _fs.EnumerateFiles(subDir, "agent-*.jsonl"))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            string aid = name.Substring("agent-".Length);
            if (aid.Length > 0)
            {
                found.Add(new Candidate(sid, aid, slug, path));
            }
        }
    }

    /// <summary>Adds new files, switching a sid to hashed keys when it appears in a second slug folder (3rd revision #8).</summary>
    private HashSet<string> Register(List<Candidate> candidates)
    {
        var fresh = new HashSet<string>(StringComparer.Ordinal);
        var knownPaths = new HashSet<string>(_files.Values.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
        List<Candidate> added = candidates.Where(c => knownPaths.Add(c.Path)).ToList();
        foreach (IGrouping<string, Candidate> group in added.GroupBy(c => c.Sid, StringComparer.Ordinal))
        {
            string sid = group.Key;
            if (!_slugsBySid.TryGetValue(sid, out List<string>? slugs))
            {
                slugs = new List<string>();
                _slugsBySid[sid] = slugs;
            }

            bool wasHashed = UsesHash(sid);
            foreach (Candidate c in group.Where(c => c.Aid is null))
            {
                if (!slugs.Contains(c.Slug, StringComparer.Ordinal))
                {
                    slugs.Add(c.Slug);
                }
            }

            if (!wasHashed && UsesHash(sid))
            {
                SwitchToHashedKeys(sid, group.Where(c => c.Aid is null).ToList());
            }

            foreach (Candidate c in group)
            {
                string key = KeyFor(c.Sid, c.Aid, c.Slug);
                _files[key] = new Tracked(key, c.Path, c.Sid, c.Aid, c.Slug);
                fresh.Add(key);
            }
        }

        return fresh;
    }

    private bool UsesHash(string sid) =>
        (_slugsBySid.TryGetValue(sid, out List<string>? slugs) && slugs.Count > 1)
        || _cursors.Keys.Any(k => k.StartsWith(sid + "@", StringComparison.Ordinal));

    private string KeyFor(string sid, string? aid, string slug)
    {
        string main = UsesHash(sid) ? sid + "@" + Hash8(slug) : sid;
        return aid is null ? main : main + "/a/" + aid;
    }

    private void SwitchToHashedKeys(string sid, List<Candidate> newMains)
    {
        // The plain "<sid>" cursor stays with the file that was already being read; for a cursor that only came from the
        // save, it goes to the file with the earlier mtime (3rd revision #8). Only names change, never offsets.
        Tracked? current = _files.Values.FirstOrDefault(f => f.Sid == sid && f.Aid is null && f.Key == sid);
        string? ownerSlug = current?.Slug;
        if (ownerSlug is null && _cursors.ContainsKey(sid))
        {
            ownerSlug = newMains
                .Select(c => (c.Slug, Stat: _fs.Stat(c.Path)))
                .OrderBy(x => x.Stat?.MtimeNs ?? long.MaxValue)
                .Select(x => x.Slug)
                .FirstOrDefault();
        }

        if (ownerSlug is not null && _cursors.Remove(sid, out FileCursor? cursor))
        {
            _cursors[sid + "@" + Hash8(ownerSlug)] = cursor;
            _dirty = true;
        }

        foreach (Tracked file in _files.Values.Where(f => f.Sid == sid).ToList())
        {
            string newKey = KeyFor(file.Sid, file.Aid, file.Slug);
            if (newKey == file.Key)
            {
                continue;
            }

            _files.Remove(file.Key);
            if (file.Aid is not null && _cursors.Remove(file.Key, out FileCursor? subCursor))
            {
                _cursors[newKey] = subCursor;
                _dirty = true;
            }

            _files[newKey] = file with { Key = newKey };
        }
    }

    private void ReadFile(Tracked file, BatchBuilder batch)
    {
        FileStat? stat = _fs.Stat(file.Path);
        if (stat is null)
        {
            // Vanished transcript: forget the memory path and drop its cursor (F3).
            _files.Remove(file.Key);
            if (_cursors.Remove(file.Key))
            {
                _dirty = true;
            }

            return;
        }

        FileCursor cursor = _cursors.TryGetValue(file.Key, out FileCursor? saved) ? saved : new FileCursor(0, -1, -1);
        if (stat.Length < cursor.Offset)
        {
            AppLog.Write(LogLevel.Warn, "Ingest", "Transcript shrank, rereading from the start: " + file.Sid);
        }

        (IReadOnlyList<ReadOnlyMemory<byte>> lines, FileCursor next) = LineReader.ReadNewLines(file.Path, cursor, _fs, stat);
        file.LastChangeMs = Math.Max(file.LastChangeMs, MtimeMs(stat));
        bool awaitingStart = file.Aid is null && !_cursors.ContainsKey(file.Key);
        for (int i = 0; i < lines.Count; i++)
        {
            ReadOnlyMemory<byte> line = lines[i];
            TranscriptExtractor.Record? record = TranscriptExtractor.Extract(line, _weights);
            if (record is null)
            {
                BrokenLines++;
                // The last line may still be being written; a broken one before it is a real fault.
                if (i < lines.Count - 1)
                {
                    batch.Faults.Add(new ParseFault(file.Sid, file.Aid));
                }

                continue;
            }

            if (awaitingStart && record.Ts is long firstTs)
            {
                batch.Starts.Add(new TranscriptStart(file.Sid, firstTs));
                awaitingStart = false;
            }

            Apply(file, record, batch);
        }

        if (!next.Equals(cursor))
        {
            _cursors[file.Key] = next;
            _dirty = true;
        }
    }

    private void Apply(Tracked file, TranscriptExtractor.Record record, BatchBuilder batch)
    {
        if (record.Type != "assistant" && record.Type != "user" && record.Type != "system")
        {
            return;
        }

        string sid = file.Sid;
        string? aid = file.Aid;
        if (record.Cwd is not null)
        {
            batch.CwdSeen.TryAdd(sid, record.Cwd);
        }

        if (record.Entrypoint is not null)
        {
            batch.Headless[sid] = !string.Equals(record.Entrypoint, "cli", StringComparison.Ordinal);
        }

        if (record.Ts is not long ts)
        {
            return;
        }

        switch (record.Type)
        {
            case "assistant":
                batch.Activity(sid, aid, ts);
                foreach (TranscriptExtractor.ContentRef block in record.Content)
                {
                    if (block.Type != "tool_use" || block.Id is null)
                    {
                        continue;
                    }

                    batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.ToolOpen, block.Id, block.Name));
                    if (block.Name == TranscriptExtractor.AskToolName)
                    {
                        batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.AskOpen, block.Id));
                    }
                }

                foreach ((string toolUseId, IReadOnlyList<AskQuestion> questions) in record.Asks)
                {
                    batch.Asks.Add(new AskContent(sid, aid, toolUseId, questions));
                }

                if (record.StopReason == "end_turn")
                {
                    batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.TurnEnd, null));
                }

                if (record.MessageId is not null && record.UsageTotal is long total)
                {
                    long delta = _seen.Credit(record.MessageId, total, ts);
                    _dirty = true;
                    if (delta > 0)
                    {
                        batch.Deltas.Add(new TokenDelta(sid, aid, record.MessageId, ts, delta));
                    }
                }

                break;
            case "user":
                batch.Activity(sid, aid, ts);
                foreach (TranscriptExtractor.ContentRef block in record.Content)
                {
                    if (block.Type == "tool_result" && block.ToolUseId is not null)
                    {
                        batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.ToolClose, block.ToolUseId));
                        batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.AskClose, block.ToolUseId));
                    }
                }

                if (record.HasInterrupted)
                {
                    batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.Interrupted, null));
                }

                if (record.HasToolDenial)
                {
                    batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.Denied, null));
                }

                break;
            default:
                if (record.Subtype == "turn_duration")
                {
                    batch.Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.TurnEnd, null));
                }

                break;
        }
    }

    private sealed record Candidate(string Sid, string? Aid, string Slug, string Path);

    private sealed record Tracked(string Key, string Path, string Sid, string? Aid, string Slug)
    {
        public long LastChangeMs { get; set; } = long.MinValue / 2;
    }

    private sealed class BatchBuilder
    {
        public List<TokenDelta> Deltas { get; } = new();

        public List<TranscriptSignal> Signals { get; } = new();

        public Dictionary<string, string> CwdSeen { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, bool> Headless { get; } = new(StringComparer.Ordinal);

        public List<AskContent> Asks { get; } = new();

        public List<ParseFault> Faults { get; } = new();

        public List<TranscriptStart> Starts { get; } = new();

        public void Activity(string sid, string? aid, long ts)
        {
            if (Signals.Count > 0)
            {
                TranscriptSignal last = Signals[^1];
                if (last.Kind == SignalKind.Activity && last.Sid == sid && last.Aid == aid && last.Ts == ts)
                {
                    return;
                }
            }

            Signals.Add(new TranscriptSignal(sid, aid, ts, SignalKind.Activity, null));
        }

        public ScanBatch Build() => new(
            Deltas.ToArray(),
            Signals.ToArray(),
            new ReadOnlyDictionary<string, string>(CwdSeen),
            new ReadOnlyDictionary<string, bool>(Headless),
            Asks.Count == 0 ? null : Asks.ToArray(),
            Faults.Count == 0 ? null : Faults.ToArray(),
            Starts.Count == 0 ? null : Starts.ToArray());
    }
}
