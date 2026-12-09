using System;
using System.IO;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>Debounce (TA14-4) and failed-write handling (TA14-3) with an injected clock.</summary>
public sealed class SaveSchedulerTests : IDisposable
{
    private const long T0 = TestSupport.FixedWallMs;
    private readonly TempDirectory _temp = new();
    private readonly FakeClock _clock = new(T0);

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void HundredChangesWithinDebounce_WriteOnce_TA14_4()
    {
        int writes = 0;
        var scheduler = new SaveScheduler(() => { writes++; return true; }, _clock);

        for (int i = 0; i < 100; i++)
        {
            long now = T0 + (i * 50);
            scheduler.MarkDirty(now);
            Assert.False(scheduler.Due(now));
        }

        long last = T0 + (99 * 50);
        Assert.False(scheduler.Due(last + 9_999));
        Assert.True(scheduler.Due(last + 10_000));
        scheduler.FlushNow();

        Assert.Equal(1, writes);
        Assert.False(scheduler.IsDirty);
        Assert.False(scheduler.Due(last + 20_000));
    }

    [Fact]
    public void ContinuousChanges_WriteAtMaxDelay()
    {
        var scheduler = new SaveScheduler(() => true, _clock);
        for (long t = 0; t < 60_000; t += 5_000)
        {
            scheduler.MarkDirty(T0 + t);
            Assert.False(scheduler.Due(T0 + t));
        }

        scheduler.MarkDirty(T0 + 60_000);
        Assert.True(scheduler.Due(T0 + 60_000));
    }

    [Fact]
    public void BackwardClockJump_RestartsDebounce()
    {
        var scheduler = new SaveScheduler(() => true, _clock);
        scheduler.MarkDirty(T0);
        Assert.False(scheduler.Due(T0 - 3_600_000));
        Assert.True(scheduler.Due(T0 - 3_600_000 + 10_000));
    }

    [Fact]
    public void FiveMoveFailures_KeepDirty_NotifyOnce_ThenSucceed_TA14_3()
    {
        Paths paths = TestSupport.PathsIn(_temp);
        var mover = new FakeFileMover();
        mover.EnqueueFailure(new IOException("sharing violation"));
        mover.EnqueueFailure(new UnauthorizedAccessException("scanner"));
        mover.EnqueueFailure(new IOException("sharing violation"));
        mover.EnqueueFailure(new UnauthorizedAccessException("scanner"));
        mover.EnqueueFailure(new IOException("sharing violation"));

        var store = new SaveStore(_clock, mover, retryMs: 0);
        Assert.Equal(LoadStatus.Fresh, store.Load(paths).Status);
        var model = new SaveModel { FirstRunMs = T0 };
        int notices = 0;
        var scheduler = new SaveScheduler(() => store.Save(model), _clock, onSaveFailed: () => notices++);

        scheduler.MarkDirty(T0);
        scheduler.FlushNow();
        Assert.True(scheduler.IsDirty);
        Assert.Equal(1, notices);
        Assert.Equal(5, mover.MoveCalls);
        Assert.False(File.Exists(paths.SavePath));

        // Retried one debounce period after the failure.
        Assert.False(scheduler.Due(T0 + 9_999));
        Assert.True(scheduler.Due(T0 + 10_000));
        scheduler.FlushNow();

        Assert.False(scheduler.IsDirty);
        Assert.Equal(1, notices);
        Assert.Equal(6, mover.MoveCalls);
        Assert.True(File.Exists(paths.SavePath));
    }

    [Fact]
    public void FailedWrite_RetriesAfterTheRetryInterval_AndReportsRecoveryOnce()
    {
        bool succeed = false;
        int recovered = 0;
        var scheduler = new SaveScheduler(() => succeed, _clock, 10_000, 60_000, retryMs: 3_000,
            onSaveSucceeded: () => recovered++);
        scheduler.MarkDirty(T0);
        scheduler.FlushNow();

        Assert.True(scheduler.LastSaveFailed);
        Assert.False(scheduler.Due(T0 + 2_999));
        Assert.True(scheduler.Due(T0 + 3_000));

        scheduler.MarkDirty(T0 + 1_000);
        Assert.True(scheduler.Due(T0 + 3_000));

        succeed = true;
        scheduler.FlushNow();
        scheduler.FlushNow();
        Assert.False(scheduler.LastSaveFailed);
        Assert.Equal(1, recovered);
    }

    [Fact]
    public void RepeatedFailureCycles_NotifyOnlyOncePerStreak()
    {
        int notices = 0;
        bool succeed = false;
        var scheduler = new SaveScheduler(() => succeed, _clock, onSaveFailed: () => notices++);
        scheduler.MarkDirty(T0);
        scheduler.FlushNow();
        scheduler.FlushNow();
        Assert.Equal(1, notices);

        succeed = true;
        scheduler.FlushNow();
        succeed = false;
        scheduler.MarkDirty(T0);
        scheduler.FlushNow();
        Assert.Equal(2, notices);
    }
}
