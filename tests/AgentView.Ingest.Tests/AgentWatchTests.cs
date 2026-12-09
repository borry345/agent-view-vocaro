using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests;

/// <summary>Persisting ancestor rule (TA1-29), watch replacement (TA1-33) and dead-while-off probing (TA1-37).</summary>
public sealed class AgentWatchTests
{
    private static AncestorRef P(int pid, long? ct = null) => new(pid, ct ?? pid * 10);

    private static AncestorRef[] Chain(params AncestorRef[] items) => items;

    [Fact]
    public void Select_PicksTheNearestSharedAncestor_TA1_29()
    {
        AncestorRef[] a = Chain(P(30), P(20), P(10));

        Assert.Equal(P(20), AgentPidSelector.Select(a, Chain(P(31), P(20), P(10)), 10));
        Assert.Null(AgentPidSelector.Select(a, Chain(P(31), new AncestorRef(20, null)), 10));
        Assert.Equal(P(10), AgentPidSelector.Select(Chain(P(30), P(10)), Chain(P(31), P(10)), 10));
        Assert.Null(AgentPidSelector.Select(Chain(P(30), P(10)), Chain(P(31), P(20), P(10)), 20));
        Assert.Null(AgentPidSelector.Select(Chain(P(20, 1)), Chain(P(20, 2)), null));
    }

    [Fact]
    public void WatchedProcessExit_IsReportedOnce()
    {
        var probe = new FakeProbe();
        probe.Add(20);
        using var watch = new AgentWatch(probe);
        watch.Observe("s", Chain(P(30), P(20)), null, 1);
        Assert.Empty(probe.Opened);

        watch.Observe("s", Chain(P(31), P(20)), null, 2);
        Assert.Empty(watch.Poll(100));
        probe.Exit(20);

        Assert.Equal(new AgentExit("s", 20, 200), Assert.Single(watch.Poll(200)));
        Assert.Empty(watch.Poll(300));
        watch.Observe("s", Chain(P(32), P(20)), null, 3);
        Assert.Equal(new[] { 20 }, probe.Opened);
        Assert.Equal(new[] { 20 }, probe.Closed);
    }

    [Fact]
    public void Resume_ReplacesTheWatch_AndClosesTheOldHandle_TA1_33()
    {
        var probe = new FakeProbe();
        probe.Add(10);
        probe.Add(20);
        probe.Add(21);
        using var watch = new AgentWatch(probe);
        watch.Observe("s", Chain(P(30), P(20), P(10)), 10, 1);
        watch.Observe("s", Chain(P(31), P(20), P(10)), 10, 2);
        watch.Observe("s", Chain(P(40), P(21), P(10)), 10, 3);
        watch.Observe("s", Chain(P(41), P(21), P(10)), 10, 4);
        watch.Observe("s", null, 10, 5);

        Assert.Equal(new[] { 20, 10, 21 }, probe.Opened);
        Assert.Equal(new[] { 20, 10 }, probe.Closed);
    }

    [Fact]
    public void ReplayedEvents_AreProbedOnlyForTheLastCandidate_TA1_37()
    {
        var probe = new FakeProbe();
        probe.Add(22, createdMs: 999);
        probe.Deny(23);
        using var watch = new AgentWatch(probe);
        foreach ((string sid, int agent) in new[] { ("gone", 21), ("reused", 22), ("denied", 23) })
        {
            watch.Observe(sid, Chain(P(30), P(11)), null, 1, replay: true);
            watch.Observe(sid, Chain(P(31), P(11)), null, 2, replay: true);
            watch.Observe(sid, Chain(P(32), P(agent)), null, 3, replay: true);
            watch.Observe(sid, Chain(P(33), P(agent)), null, 4, replay: true);
        }

        Assert.Empty(probe.Opened);

        IReadOnlyList<AgentExit> exits = watch.ProbeDeferred(500);

        Assert.Equal(new[] { new AgentExit("gone", 21, 500), new AgentExit("reused", 22, 500) }, exits.OrderBy(e => e.Pid));
        Assert.Equal(new[] { 21, 22, 23 }, probe.Opened.OrderBy(p => p));
        Assert.Empty(watch.ProbeDeferred(600));
        Assert.Empty(watch.Poll(600));
    }

    [Fact]
    public void LiveCandidateAlreadyGone_IsReportedByTheNextPoll()
    {
        var probe = new FakeProbe();
        using var watch = new AgentWatch(probe);
        watch.Observe("s", Chain(P(30), P(20)), null, 1);
        watch.Observe("s", Chain(P(31), P(20)), null, 2);

        Assert.Equal(new AgentExit("s", 20, 700), Assert.Single(watch.Poll(700)));
    }

    [Fact]
    public void RealProbe_SeesThisProcess_AndAgreesWithTheHookOnCreationTime()
    {
        var probe = new ProcessProbe();

        Assert.Equal(ProbeOpen.Opened, probe.Open(Environment.ProcessId, out IProcessHandle? handle));
        using (handle)
        {
            long expected = new DateTimeOffset(System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime()).ToUnixTimeMilliseconds();
            Assert.InRange(handle!.CreationTimeMs, expected - 1, expected + 1);
            Assert.False(handle.HasExited);
        }

        Assert.Equal(ProbeOpen.NotFound, probe.Open(int.MaxValue - 3, out _));
    }

    private sealed class FakeProbe : IProcessProbe
    {
        private readonly Dictionary<int, long> _created = new();
        private readonly HashSet<int> _exited = new();
        private readonly HashSet<int> _denied = new();

        public List<int> Opened { get; } = new();

        public List<int> Closed { get; } = new();

        public void Add(int pid, long? createdMs = null) => _created[pid] = createdMs ?? pid * 10;

        public void Exit(int pid) => _exited.Add(pid);

        public void Deny(int pid) => _denied.Add(pid);

        public ProbeOpen Open(int pid, out IProcessHandle? handle)
        {
            Opened.Add(pid);
            handle = null;
            if (_denied.Contains(pid))
            {
                return ProbeOpen.Denied;
            }

            if (!_created.TryGetValue(pid, out long created))
            {
                return ProbeOpen.NotFound;
            }

            handle = new Handle(this, pid, created);
            return ProbeOpen.Opened;
        }

        private sealed class Handle(FakeProbe owner, int pid, long created) : IProcessHandle
        {
            public long CreationTimeMs => created;

            public bool HasExited => owner._exited.Contains(pid);

            public void Dispose() => owner.Closed.Add(pid);
        }
    }
}
