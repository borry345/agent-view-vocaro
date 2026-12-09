using System.Collections.Generic;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Ingest.Tests;

public sealed class SeenIdsTests
{
    private const long Day = TestSupport.DayMs;
    private static readonly long T0 = TestSupport.Day0Ms;

    private static SeenIds Empty(long firstRun, long lastIngest) => new(new Dictionary<string, SeenIdEntry>(), firstRun, lastIngest, 7);

    [Fact]
    public void SameIdRepeated_IsCreditedOnce_TA3()
    {
        SeenIds seen = Empty(T0, T0);

        Assert.Equal(100, seen.Credit("m1", 100, T0 + 1));
        Assert.Equal(0, seen.Credit("m1", 100, T0 + 2));
        Assert.Equal(0, seen.Credit("m1", 100, T0 + 3));
    }

    [Fact]
    public void StreamingIncrease_PaysOnlyTheDifference_TA3()
    {
        SeenIds seen = Empty(T0, T0);

        Assert.Equal(50, seen.Credit("m1", 50, T0 + 1));
        Assert.Equal(30, seen.Credit("m1", 80, T0 + 2));
        Assert.Equal(0, seen.Credit("m1", 60, T0 + 3));
        Assert.Equal(new SeenIdEntry(80, T0 + 3), seen.Snapshot()["m1"]);
    }

    [Fact]
    public void BeforeFirstRun_IsNeverCredited_R5()
    {
        SeenIds seen = Empty(T0, T0);

        Assert.Equal(0, seen.Credit("old", 100, T0 - 1));
        Assert.Equal(0, seen.Count);
    }

    [Fact]
    public void WindowAnchorsOnLastIngest_NotNow_LongOffStillCredited_R3()
    {
        // App off for 10 days after last_ingest: messages from that gap are still paid.
        long lastIngest = T0 + (30 * Day);
        SeenIds seen = Empty(T0, lastIngest);

        Assert.Equal(40, seen.Credit("gap", 40, lastIngest + (3 * Day)));
        Assert.Equal(0, seen.Credit("copied-old", 40, lastIngest - (7 * Day) - 1));
        Assert.Equal(lastIngest - (7 * Day), seen.LowerBoundMs);
    }

    [Fact]
    public void Expire_DropsIdsOlderThanWindow_FromLastIngest()
    {
        var saved = new Dictionary<string, SeenIdEntry>
        {
            ["keep"] = new SeenIdEntry(1, T0 + (5 * Day)),
            ["drop"] = new SeenIdEntry(1, T0 + Day - 1),
        };
        var seen = new SeenIds(saved, T0, T0 + (8 * Day), 7);

        Assert.Equal(1, seen.Expire());
        Assert.True(seen.Snapshot().ContainsKey("keep"));
        Assert.False(seen.Snapshot().ContainsKey("drop"));
    }

    [Fact]
    public void Snapshot_IsAnIndependentCopy()
    {
        SeenIds seen = Empty(T0, T0);
        seen.Credit("m1", 1, T0);
        IReadOnlyDictionary<string, SeenIdEntry> snapshot = seen.Snapshot();

        seen.Credit("m2", 1, T0);

        Assert.Single(snapshot);
    }
}
