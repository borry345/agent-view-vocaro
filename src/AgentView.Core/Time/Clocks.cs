using System;

namespace AgentView.Core.Time;

/// <summary>R6 clock rules: per-tick simulation increment, non-decreasing game day, elapsed and future clamp.</summary>
public sealed class Clocks
{
    /// <summary>Default gap threshold (timing.gap_threshold_sec = 180).</summary>
    public const long DefaultGapThresholdMs = 180_000;

    /// <summary>Default game day length (timing.game_day_hours = 12).</summary>
    public const long DefaultGameDayMs = 12L * 60 * 60 * 1000;

    private readonly long _gapThresholdMs;
    private readonly long _gameDayMs;
    private readonly long _firstRunMs;
    private long _lastGameDay;
    private bool _hasPrevious;
    private long _prevWallMs;
    private long _prevMonoMs;

    /// <summary>Creates the rules for a save baseline; lastGameDay is the saved last_game_day.</summary>
    public Clocks(long firstRunMs, long lastGameDay = 0, long gapThresholdMs = DefaultGapThresholdMs, long gameDayMs = DefaultGameDayMs)
    {
        if (gapThresholdMs <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gapThresholdMs), "Gap threshold must be positive.");
        }

        if (gameDayMs <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gameDayMs), "Game day length must be positive.");
        }

        _firstRunMs = firstRunMs;
        _lastGameDay = Math.Max(0, lastGameDay);
        _gapThresholdMs = gapThresholdMs;
        _gameDayMs = gameDayMs;
    }

    /// <summary>Largest game day returned so far (persist as last_game_day).</summary>
    public long LastGameDay => _lastGameDay;

    /// <summary>Advances one tick. Sim = max(0, min(dMono, dWall)), or 0 when either delta exceeds the gap threshold.</summary>
    public TickDelta Tick(long wallMs, long monoMs)
    {
        if (!_hasPrevious)
        {
            Rebase(wallMs, monoMs);
            return new TickDelta(wallMs, 0, false);
        }

        long deltaWall = wallMs - _prevWallMs;
        long deltaMono = monoMs - _prevMonoMs;
        _prevWallMs = wallMs;
        _prevMonoMs = monoMs;

        if (deltaWall > _gapThresholdMs || deltaMono > _gapThresholdMs)
        {
            return new TickDelta(wallMs, 0, true);
        }

        return new TickDelta(wallMs, Math.Max(0, Math.Min(deltaMono, deltaWall)), false);
    }

    /// <summary>Sets the previous tick without producing simulation time (start, gate reopen).</summary>
    public void Rebase(long wallMs, long monoMs)
    {
        _prevWallMs = wallMs;
        _prevMonoMs = monoMs;
        _hasPrevious = true;
    }

    /// <summary>Game day = floor(elapsed / day) + 1, never lower than any value returned before.</summary>
    public long GameDay(long wallMs)
    {
        long computed = (Elapsed(wallMs, _firstRunMs) / _gameDayMs) + 1;
        if (computed > _lastGameDay)
        {
            _lastGameDay = computed;
        }

        return _lastGameDay;
    }

    /// <summary>Elapsed time max(0, now - t).</summary>
    public static long Elapsed(long now, long t) => Math.Max(0, now - t);

    /// <summary>Clamps a stored time in the future back to now.</summary>
    public static long ClampFuture(long t, long now) => t > now ? now : t;
}
