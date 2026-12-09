using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AgentView.Core.Contracts;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>
/// Reads daily hook event files "events-YYYY-MM-DD.jsonl" (R10, plan 1 cursor {File, Offset}) in name order, consuming
/// up to the last '\n' (R4). Broken lines are skipped and counted. One thread at a time (5.1 thread rule).
/// </summary>
public sealed class EventReader : IEventSource
{
    private static readonly Regex FileNamePattern = new(@"^events-(\d{4})-(\d{2})-(\d{2})\.jsonl$", RegexOptions.CultureInvariant);

    private readonly string _dir;
    private readonly IFileProbe _fs;

    // Memory-only (size, mtime) per file so unchanged files are not reopened (R4); never saved.
    private readonly Dictionary<string, FileCursor> _seen = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a reader over dir starting at cursor (File null = from the first retained file).</summary>
    public EventReader(string dir, EventCursor cursor, IFileProbe fs)
    {
        ArgumentException.ThrowIfNullOrEmpty(dir);
        ArgumentNullException.ThrowIfNull(cursor);
        ArgumentNullException.ThrowIfNull(fs);
        _dir = dir;
        _fs = fs;
        Cursor = cursor;
    }

    /// <summary>Position consumed so far (plan 1 shape).</summary>
    public EventCursor Cursor { get; private set; }

    private readonly List<string> _brokenSids = new();

    /// <summary>Sessions whose lines broke the record shape since the last call (F1 error flag).</summary>
    public IReadOnlyList<string> TakeBrokenSids()
    {
        string[] taken = _brokenSids.ToArray();
        _brokenSids.Clear();
        return taken;
    }

    /// <summary>Number of broken lines skipped by Poll since construction (content is never logged).</summary>
    public int BrokenLines { get; private set; }

    /// <summary>Reads from Cursor to the last newline of the newest file and advances Cursor.</summary>
    public IReadOnlyList<HookEvent> Poll()
    {
        var events = new List<HookEvent>();
        List<string> files = ListFiles();
        int start = StartIndex(files, Cursor, out long startOffset);
        for (int i = start; i < files.Count; i++)
        {
            string name = files[i];
            long offset = i == start ? startOffset : 0;
            FileCursor from = _seen.TryGetValue(name, out FileCursor? known) && known.Offset == offset
                ? known
                : new FileCursor(offset, -1, -1);
            (IReadOnlyList<ReadOnlyMemory<byte>> lines, FileCursor next) = LineReader.ReadNewLines(Path.Combine(_dir, name), from, _fs);
            foreach (ReadOnlyMemory<byte> line in lines)
            {
                (HookEvent? ev, string? brokenSid) = EventRecordParser.ParseDetailed(line.Span);
                if (ev is null)
                {
                    BrokenLines++;
                    if (brokenSid is not null)
                    {
                        _brokenSids.Add(brokenSid);
                    }
                }
                else
                {
                    events.Add(ev);
                }
            }

            _seen[name] = next;
            Cursor = new EventCursor(name, next.Offset, null, null);
        }

        return events;
    }

    /// <summary>Events from the first retained file up to (not including) until; Cursor is not changed.</summary>
    public IEnumerable<HookEvent> ReplayAll(EventCursor until)
    {
        ArgumentNullException.ThrowIfNull(until);
        if (until.File is null)
        {
            yield break;
        }

        foreach (string name in ListFiles())
        {
            int order = string.CompareOrdinal(name, until.File);
            if (order > 0)
            {
                yield break;
            }

            string path = Path.Combine(_dir, name);
            IReadOnlyList<ReadOnlyMemory<byte>> lines = order < 0
                ? LineReader.ReadNewLines(path, new FileCursor(0, -1, -1), _fs).Lines
                : LineReader.ReadPrefixLines(path, until.Offset, _fs);
            foreach (ReadOnlyMemory<byte> line in lines)
            {
                HookEvent? ev = EventRecordParser.Parse(line.Span);
                if (ev is not null)
                {
                    yield return ev;
                }
            }

            if (order == 0)
            {
                yield break;
            }
        }
    }

    /// <summary>Moves Cursor to the end (last '\n') of the newest file (baseline, K3) and returns it.</summary>
    public EventCursor SeekEnd()
    {
        List<string> files = ListFiles();
        if (files.Count == 0)
        {
            Cursor = new EventCursor(null, 0, null, null);
            return Cursor;
        }

        string last = files[^1];
        long end = LineReader.LastNewlineEnd(Path.Combine(_dir, last), _fs);
        Cursor = new EventCursor(last, end, null, null);
        return Cursor;
    }

    /// <summary>
    /// Deletes files strictly before savedCursor.File whose whole day is older than retentionDays (F18 step 6). Call only
    /// after FlushNow saved the cursor. Delete failures are skipped silently; returns the number of files deleted.
    /// </summary>
    public int Prune(long nowMs, int retentionDays, EventCursor savedCursor)
    {
        ArgumentNullException.ThrowIfNull(savedCursor);
        if (savedCursor.File is null || retentionDays < 0)
        {
            return 0;
        }

        const long DayMs = 24L * 60 * 60 * 1000;
        int deleted = 0;
        foreach (string name in ListFiles())
        {
            if (string.CompareOrdinal(name, savedCursor.File) >= 0)
            {
                break;
            }

            long? dayStart = DayStartMs(name);
            if (dayStart is null || dayStart.Value + DayMs + (retentionDays * DayMs) > nowMs)
            {
                continue;
            }

            if (_fs.TryDelete(Path.Combine(_dir, name)))
            {
                _seen.Remove(name);
                deleted++;
            }
        }

        return deleted;
    }

    private static int StartIndex(List<string> files, EventCursor cursor, out long offset)
    {
        offset = 0;
        if (cursor.File is null)
        {
            return 0;
        }

        for (int i = 0; i < files.Count; i++)
        {
            int order = string.CompareOrdinal(files[i], cursor.File);
            if (order == 0)
            {
                offset = cursor.Offset;
                return i;
            }

            if (order > 0)
            {
                // The cursor file is gone (manual delete): first later file from offset 0 (3rd revision #14).
                return i;
            }
        }

        return files.Count;
    }

    private static long? DayStartMs(string name)
    {
        Match m = FileNamePattern.Match(name);
        if (!m.Success)
        {
            return null;
        }

        if (!DateTime.TryParseExact(m.Groups[1].Value + "-" + m.Groups[2].Value + "-" + m.Groups[3].Value, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime day))
        {
            return null;
        }

        return new DateTimeOffset(day, TimeSpan.Zero).ToUnixTimeMilliseconds();
    }

    private List<string> ListFiles() =>
        _fs.EnumerateFiles(_dir, "events-*.jsonl")
            .Select(Path.GetFileName)
            .Where(n => n is not null && FileNamePattern.IsMatch(n))
            .Select(n => n!)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
}
