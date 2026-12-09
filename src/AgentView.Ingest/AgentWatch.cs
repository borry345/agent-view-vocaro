using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>
/// Watches each session's agent process by handle (R42). One thread at a time: the ingest worker, or the UI thread while the
/// worker is parked. Replayed events only update the candidate; ProbeDeferred opens the last one afterwards.
/// </summary>
public sealed class AgentWatch : IDisposable
{
    private readonly IProcessProbe _probe;
    private readonly Dictionary<string, Watched> _sessions = new(StringComparer.Ordinal);
    private readonly List<(string Sid, int Pid)> _foundGone = new();

    /// <summary>Creates a watch over probe.</summary>
    public AgentWatch(IProcessProbe probe)
    {
        ArgumentNullException.ThrowIfNull(probe);
        _probe = probe;
    }

    /// <summary>Feeds one event's chain (events of a session in ts order). Events without a chain are not counted.</summary>
    public void Observe(string sid, IReadOnlyList<AncestorRef>? ancestors, int? hostPid, long eventTs, bool replay = false)
    {
        if (string.IsNullOrEmpty(sid) || ancestors is null)
        {
            return;
        }

        if (!_sessions.TryGetValue(sid, out Watched? session))
        {
            _sessions[sid] = new Watched { Chain = ancestors };
            return;
        }

        AncestorRef? candidate = AgentPidSelector.Select(session.Chain, ancestors, hostPid);
        session.Chain = ancestors;
        if (candidate == session.Candidate)
        {
            return;
        }

        session.Close();
        session.Candidate = candidate;
        session.Deferred = replay && candidate is not null;
        if (!replay)
        {
            Open(sid, session);
        }
    }

    /// <summary>Opens the candidates left by replay and returns the ones already gone.</summary>
    public IReadOnlyList<AgentExit> ProbeDeferred(long nowMs)
    {
        foreach ((string sid, Watched session) in _sessions)
        {
            if (session.Deferred)
            {
                session.Deferred = false;
                Open(sid, session);
            }
        }

        return TakeGone(nowMs);
    }

    /// <summary>Exits seen since the last call; each watched process is reported once.</summary>
    public IReadOnlyList<AgentExit> Poll(long nowMs)
    {
        foreach ((string sid, Watched session) in _sessions)
        {
            if (session.Handle is { HasExited: true })
            {
                _foundGone.Add((sid, session.Candidate!.Value.Pid));
                session.Close();
            }
        }

        return TakeGone(nowMs);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (Watched session in _sessions.Values)
        {
            session.Close();
        }

        _sessions.Clear();
    }

    private void Open(string sid, Watched session)
    {
        if (session.Candidate is not { CtMs: long createdMs } candidate)
        {
            return;
        }

        ProbeOpen outcome = _probe.Open(candidate.Pid, out IProcessHandle? handle);
        if (outcome == ProbeOpen.Opened && handle!.CreationTimeMs == createdMs)
        {
            session.Handle = handle;
            return;
        }

        // A missing process, or another one under the same id, proves the agent is gone; Denied proves nothing.
        handle?.Dispose();
        if (outcome != ProbeOpen.Denied)
        {
            _foundGone.Add((sid, candidate.Pid));
        }
    }

    private IReadOnlyList<AgentExit> TakeGone(long nowMs)
    {
        if (_foundGone.Count == 0)
        {
            return Array.Empty<AgentExit>();
        }

        var exits = _foundGone.ConvertAll(g => new AgentExit(g.Sid, g.Pid, nowMs));
        _foundGone.Clear();
        return exits;
    }

    private sealed class Watched
    {
        public IReadOnlyList<AncestorRef> Chain { get; set; } = Array.Empty<AncestorRef>();

        public AncestorRef? Candidate { get; set; }

        public IProcessHandle? Handle { get; set; }

        public bool Deferred { get; set; }

        public void Close()
        {
            Handle?.Dispose();
            Handle = null;
        }
    }
}
