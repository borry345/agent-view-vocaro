using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>
/// R3 single owner: one global message id set (file independent) with a time window. The window is anchored on the saved
/// last_ingest_ms, not on now, so messages written while the app was off longer than the window are still credited.
/// </summary>
public sealed class SeenIds
{
    private const long DayMs = 24L * 60 * 60 * 1000;

    private readonly Dictionary<string, SeenIdEntry> _entries;

    /// <summary>Creates the set from saved seen_ids, first_run_ms, last_ingest_ms and ingest.dedupe_window_days.</summary>
    public SeenIds(IReadOnlyDictionary<string, SeenIdEntry> saved, long firstRunMs, long lastIngestMs, int windowDays)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (windowDays < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(windowDays), windowDays, "The dedupe window must be at least one day (R13).");
        }

        _entries = new Dictionary<string, SeenIdEntry>(saved, StringComparer.Ordinal);
        FirstRunMs = firstRunMs;
        LastIngestMs = lastIngestMs;
        WindowMs = windowDays * DayMs;
    }

    /// <summary>Baseline time; records older than this are never credited.</summary>
    public long FirstRunMs { get; }

    /// <summary>Start time of the last finished ingest tick (window anchor).</summary>
    public long LastIngestMs { get; internal set; }

    /// <summary>Window length in ms.</summary>
    public long WindowMs { get; }

    /// <summary>Number of ids held.</summary>
    public int Count => _entries.Count;

    /// <summary>Earliest creditable record time: max(first_run_ms, last_ingest_ms - window).</summary>
    public long LowerBoundMs => Math.Max(FirstRunMs, LastIngestMs - WindowMs);

    /// <summary>
    /// Returns the amount to credit for message id at total (weighted) and record time ts: max(0, total - credited so far).
    /// Records before LowerBoundMs return 0 and are not recorded. Streaming updates of the same id pay only the increase.
    /// </summary>
    public long Credit(string id, long total, long ts)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (ts < LowerBoundMs)
        {
            return 0;
        }

        long prev = _entries.TryGetValue(id, out SeenIdEntry? entry) ? entry.Total : 0;
        long delta = Math.Max(0, total - prev);
        _entries[id] = new SeenIdEntry(Math.Max(prev, total), ts);
        return delta;
    }

    /// <summary>Removes ids whose last seen ts is older than LastIngestMs - window; returns the number removed.</summary>
    public int Expire()
    {
        long limit = LastIngestMs - WindowMs;
        var stale = new List<string>();
        foreach (KeyValuePair<string, SeenIdEntry> pair in _entries)
        {
            if (pair.Value.LastTs < limit)
            {
                stale.Add(pair.Key);
            }
        }

        foreach (string id in stale)
        {
            _entries.Remove(id);
        }

        return stale.Count;
    }

    /// <summary>Immutable copy of the current entries.</summary>
    public IReadOnlyDictionary<string, SeenIdEntry> Snapshot() =>
        new ReadOnlyDictionary<string, SeenIdEntry>(new Dictionary<string, SeenIdEntry>(_entries, StringComparer.Ordinal));
}
