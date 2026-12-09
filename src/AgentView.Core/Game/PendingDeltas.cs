using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>F1 K1 hold queue: token deltas of sessions not open yet, kept per sid for at most T from their first arrival.</summary>
internal sealed class PendingDeltas
{
    private readonly Dictionary<string, Held> _bySid = new(StringComparer.Ordinal);

    /// <summary>Total held deltas.</summary>
    public int Count => _bySid.Values.Sum(h => h.Deltas.Count);

    /// <summary>Holds a delta received at wall time now.</summary>
    public void Add(TokenDelta delta, long now)
    {
        if (!_bySid.TryGetValue(delta.Sid, out Held? held))
        {
            held = new Held(now);
            _bySid[delta.Sid] = held;
        }

        held.Deltas.Add(delta);
    }

    /// <summary>Removes and returns the held deltas of sid (empty when none).</summary>
    public IReadOnlyList<TokenDelta> Take(string sid)
    {
        if (!_bySid.Remove(sid, out Held? held))
        {
            return Array.Empty<TokenDelta>();
        }

        return held.Deltas;
    }

    /// <summary>Drops sessions whose first held delta arrived ttlMs or more before now; returns the dropped delta count.</summary>
    public int Expire(long now, long ttlMs)
    {
        List<string> stale = _bySid.Where(p => now - p.Value.FirstAt >= ttlMs).Select(p => p.Key).ToList();
        int dropped = 0;
        foreach (string sid in stale)
        {
            dropped += _bySid[sid].Deltas.Count;
            _bySid.Remove(sid);
        }

        return dropped;
    }

    private sealed class Held
    {
        public Held(long firstAt)
        {
            FirstAt = firstAt;
        }

        public long FirstAt { get; }

        public List<TokenDelta> Deltas { get; } = new();
    }
}
