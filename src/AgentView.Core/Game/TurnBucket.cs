using System.Collections.Generic;
using AgentView.Core.Numerics;

namespace AgentView.Core.Game;

/// <summary>
/// F12 turn bucket of one session (not saved). Open = tokens of the running turn; Closing = tokens of a turn whose main Stop
/// (ts = s) arrived and that waits for one transcript poll finished after s + G. While closing, deltas with ts &lt;= s go to the
/// closing turn and later ones to the open turn; deltas with ts &lt;= the last settled stop are not counted for xp.
/// </summary>
internal sealed class TurnBucket
{
    private readonly List<(long Ts, long Tokens)> _open = new();
    private long _closingTokens;

    /// <summary>Stop ts of the turn waiting for its close poll, or null.</summary>
    public long? ClosingStopTs { get; private set; }

    /// <summary>Stop ts of the last settled turn.</summary>
    public long LastSettledStopTs { get; private set; } = long.MinValue;

    /// <summary>Adds a delta that already passed R5.</summary>
    public void Add(long ts, long tokens)
    {
        if (tokens <= 0)
        {
            return;
        }

        if (ClosingStopTs is long stop && ts <= stop)
        {
            _closingTokens = SaturatingMath.Add(_closingTokens, tokens, out _);
            return;
        }

        if (ts <= LastSettledStopTs)
        {
            return;
        }

        _open.Add((ts, tokens));
    }

    /// <summary>
    /// Marks a main Stop at stopTs: open tokens with ts &lt;= stopTs move to the closing turn. If another turn was already closing
    /// it is settled first and its tokens are returned (a repeated Stop with ts &lt;= the closing one is ignored, returns null).
    /// </summary>
    public long? BeginClose(long stopTs)
    {
        long? settled = null;
        if (ClosingStopTs is long previous)
        {
            if (stopTs <= previous)
            {
                return null;
            }

            settled = FinishClosing();
        }

        ClosingStopTs = stopTs;
        _closingTokens = 0;
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            if (_open[i].Ts <= stopTs)
            {
                _closingTokens = SaturatingMath.Add(_closingTokens, _open[i].Tokens, out _);
                _open.RemoveAt(i);
            }
        }

        return settled;
    }

    /// <summary>Ends the closing turn and returns its tokens (0 when none is closing).</summary>
    public long FinishClosing()
    {
        if (ClosingStopTs is not long stop)
        {
            return 0;
        }

        long tokens = _closingTokens;
        LastSettledStopTs = stop;
        ClosingStopTs = null;
        _closingTokens = 0;
        return tokens;
    }

    /// <summary>Takes and clears the open turn's tokens.</summary>
    public long TakeOpen()
    {
        long sum = 0;
        foreach ((long _, long tokens) in _open)
        {
            sum = SaturatingMath.Add(sum, tokens, out _);
        }

        _open.Clear();
        return sum;
    }
}
