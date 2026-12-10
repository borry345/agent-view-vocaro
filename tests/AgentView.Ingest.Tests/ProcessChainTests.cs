using System.Collections.Generic;
using AgentView.Hook;
using Xunit;

namespace AgentView.Ingest.Tests;

/// <summary>host_pid selection (TA1-19) and the ancestor walk (TA1-30).</summary>
public sealed class ProcessChainTests
{
    private static readonly Dictionary<int, int> Chain = new() { [100] = 30, [30] = 20, [20] = 10, [10] = 1, [1] = 0 };

    private static long?[][]? Walk(Dictionary<int, int> parents, Dictionary<int, long?> times, int? host = null, int max = 16) =>
        ProcessChain.Walk(100, 5000, parents, pid => times.TryGetValue(pid, out long? t) ? t : null, host, max);

    private static Dictionary<int, long?> Times() => new() { [30] = 4000, [20] = 3000, [10] = 2000, [1] = 1000 };

    // F22 (TerminalJump): a default-terminal handoff leaves the terminal out of the parent chain.
    [Fact]
    public void SelectConsoleHost_TakesTheWindowOwningTheFirstAncestorConsole()
    {
        var chain = new[] { 10, 20, 30 };
        var consoles = new System.Collections.Generic.Dictionary<int, int> { [20] = 900, [30] = 901 };

        Assert.Equal(900, ProcessChain.SelectConsoleHost(chain, p => consoles.TryGetValue(p, out int o) ? o : null, 1));
        Assert.Equal(901, ProcessChain.SelectConsoleHost(chain, p => consoles.TryGetValue(p, out int o) ? o : null, 900));
        Assert.Null(ProcessChain.SelectConsoleHost(chain, _ => null, 1));
    }

    [Fact]
    public void SelectHost_PicksTheNearestWindowOwner_AndSkipsTheShell()
    {
        var chain = new[] { 30, 20, 10 };

        Assert.Equal(20, ProcessChain.SelectHost(chain, new HashSet<int> { 10, 20 }, 1));
        Assert.Null(ProcessChain.SelectHost(chain, new HashSet<int> { 10 }, 10));
        Assert.Null(ProcessChain.SelectHost(System.Array.Empty<int>(), new HashSet<int> { 10 }, null));
    }

    [Fact]
    public void Parents_StopsAtACycle()
    {
        var cycle = new Dictionary<int, int> { [100] = 30, [30] = 20, [20] = 30 };

        Assert.Equal(new[] { 30, 20 }, ProcessChain.Parents(100, cycle));
    }

    [Fact]
    public void Walk_ReturnsPairsNearestFirst()
    {
        Assert.Equal(new[] { new long?[] { 30, 4000 }, new long?[] { 20, 3000 }, new long?[] { 10, 2000 }, new long?[] { 1, 1000 } },
            Walk(Chain, Times()));
    }

    [Fact]
    public void Walk_StopsBeforeAParentYoungerThanItsChild()
    {
        Dictionary<int, long?> times = Times();
        times[20] = 4500;

        Assert.Equal(new[] { new long?[] { 30, 4000 } }, Walk(Chain, times));
    }

    [Fact]
    public void Walk_KeepsAnUnreadableEntryThenStops()
    {
        Dictionary<int, long?> times = Times();
        times[20] = null;

        Assert.Equal(new[] { new long?[] { 30, 4000 }, new long?[] { 20, null } }, Walk(Chain, times));
    }

    [Fact]
    public void Walk_StopsAtTheHostAndAtTheCap()
    {
        Assert.Equal(2, Walk(Chain, Times(), host: 20)!.Length);
        Assert.Single(Walk(Chain, Times(), max: 1)!);
        Assert.Null(Walk(new Dictionary<int, int>(), Times()));
    }

    [Fact]
    public void FileTime_ConvertsToUnixMs() =>
        Assert.Equal(1500, ProcessChain.ToUnixMs(116_444_736_000_000_000L + 15_000_000L + 9_999L));
}
