using System;
using AgentView.Core.Contracts;
using AgentView.Core.Logging;
using AgentView.Core.Time;

namespace AgentView.Save;

/// <summary>
/// Save debounce (N5): write once 10 s after the last change or 60 s after the first, whichever comes first.
/// A failed write keeps the dirty flag, notifies once per failure streak and retries after the retry interval (N21).
/// </summary>
public sealed class SaveScheduler : ISaveFlusher
{
    private const string LogCategory = "Base";

    private readonly Func<bool> _save;
    private readonly IClockSource _clock;
    private readonly long _debounceMs;
    private readonly long _maxDelayMs;
    private readonly Action? _onSaveFailed;
    private readonly long _retryMs;
    private readonly Action? _onSaveSucceeded;
    private bool _dirty;
    private long _failedMs;
    private long _firstDirtyMs;
    private long _lastDirtyMs;

    /// <summary>save performs the write (true = written); onSaveFailed and onSaveSucceeded report the start and end of a failure streak.</summary>
    public SaveScheduler(Func<bool> save, IClockSource clock, long debounceMs = 10_000, long maxDelayMs = 60_000, Action? onSaveFailed = null,
        long? retryMs = null, Action? onSaveSucceeded = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(clock);
        if (debounceMs < 0 || maxDelayMs < debounceMs)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDelayMs), "Require 0 <= debounce <= max delay.");
        }

        _save = save;
        _clock = clock;
        _debounceMs = debounceMs;
        _maxDelayMs = maxDelayMs;
        _onSaveFailed = onSaveFailed;
        _retryMs = retryMs ?? debounceMs;
        _onSaveSucceeded = onSaveSucceeded;
    }

    /// <summary>True while changes are waiting to be written.</summary>
    public bool IsDirty => _dirty;

    /// <summary>True from a failed write until the next successful one.</summary>
    public bool LastSaveFailed { get; private set; }

    /// <summary>Marks the save dirty at wall time now.</summary>
    public void MarkDirty(long now)
    {
        if (!_dirty)
        {
            _dirty = true;
            _firstDirtyMs = now;
        }

        _lastDirtyMs = now;
    }

    /// <summary>True when a dirty save should be written at wall time now. A backward clock jump restarts the debounce.</summary>
    public bool Due(long now)
    {
        if (!_dirty)
        {
            return false;
        }

        if (now < _firstDirtyMs || now < _lastDirtyMs)
        {
            _firstDirtyMs = now;
            _lastDirtyMs = now;
            return false;
        }

        if (LastSaveFailed)
        {
            // Later changes do not postpone the retry. A backward clock jump restarts the interval.
            _failedMs = Math.Min(_failedMs, now);
            return now - _failedMs >= _retryMs;
        }

        return now - _lastDirtyMs >= _debounceMs || now - _firstDirtyMs >= _maxDelayMs;
    }

    /// <summary>Writes immediately regardless of debounce.</summary>
    public void FlushNow()
    {
        if (_save())
        {
            _dirty = false;
            if (LastSaveFailed)
            {
                LastSaveFailed = false;
                _onSaveSucceeded?.Invoke();
            }

            return;
        }

        long now = _clock.WallMs();
        _dirty = true;
        _firstDirtyMs = now;
        _lastDirtyMs = now;
        AppLog.Write(LogLevel.Warn, LogCategory, "Save failed; kept dirty for a retry.");
        _failedMs = now;
        if (!LastSaveFailed)
        {
            LastSaveFailed = true;
            _onSaveFailed?.Invoke();
        }
    }
}
