using System;
using System.Collections.Generic;

namespace AgentView.Hook;

/// <summary>Pure rules over a process snapshot (5a R27, R42). Only ids and creation times are used, never names or paths.</summary>
internal static class ProcessChain
{
    /// <summary>Longest parent chain walked (shared by host_pid and ancestors; to be confirmed by M25/M27).</summary>
    public const int MaxDepth = 16;

    /// <summary>FILETIME (UTC, 100 ns) to Unix ms, rounded down. Ingest.ProcessProbe uses the same formula (TA1-29).</summary>
    public static long ToUnixMs(long fileTime) => (fileTime - 116_444_736_000_000_000L) / 10_000L;

    /// <summary>Parents of selfPid, nearest first; stops at a cycle, a missing parent or MaxDepth.</summary>
    public static List<int> Parents(int selfPid, IReadOnlyDictionary<int, int> parentOf)
    {
        var chain = new List<int>();
        var seen = new HashSet<int> { selfPid };
        int pid = selfPid;
        while (chain.Count < MaxDepth && parentOf.TryGetValue(pid, out int parent) && parent != 0 && seen.Add(parent)
               && parentOf.ContainsKey(parent))
        {
            chain.Add(parent);
            pid = parent;
        }

        return chain;
    }

    /// <summary>R27: the nearest ancestor that owns a visible top level window, the shell process excluded.</summary>
    public static int? SelectHost(IReadOnlyList<int> ancestorChain, IReadOnlySet<int> windowOwnerPids, int? shellPid)
    {
        foreach (int pid in ancestorChain)
        {
            if (pid != shellPid && windowOwnerPids.Contains(pid))
            {
                return pid;
            }
        }

        return null;
    }

    /// <summary>
    /// F22: with a default-terminal handoff the terminal is not an ancestor, but it owns the console window of one. The
    /// nearest ancestor whose console has a visible owner decides; the shell process is excluded.
    /// </summary>
    public static int? SelectConsoleHost(IReadOnlyList<int> ancestorChain, Func<int, int?> consoleOwnerOf, int? shellPid)
    {
        foreach (int pid in ancestorChain)
        {
            if (consoleOwnerOf(pid) is int owner && owner != shellPid)
            {
                return owner;
            }
        }

        return null;
    }

    /// <summary>
    /// R42: [pid, creation ms] pairs, nearest first. A parent created after its child is a reused id and ends the walk; an
    /// unreadable creation time is recorded as null and ends it; hostPid is included and ends it. Empty is null.
    /// </summary>
    public static long?[][]? Walk(int selfPid, long selfCtMs, IReadOnlyDictionary<int, int> parentOf, Func<int, long?> ctMsOf,
                                  int? hostPid, int maxCount)
    {
        var result = new List<long?[]>();
        long childCtMs = selfCtMs;
        foreach (int pid in Parents(selfPid, parentOf))
        {
            if (result.Count >= maxCount)
            {
                break;
            }

            long? createdMs = ctMsOf(pid);
            if (createdMs > childCtMs)
            {
                break;
            }

            result.Add(new long?[] { pid, createdMs });
            if (createdMs is null || pid == hostPid)
            {
                break;
            }

            childCtMs = createdMs.Value;
        }

        return result.Count == 0 ? null : result.ToArray();
    }
}
