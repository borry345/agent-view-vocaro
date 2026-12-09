using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using AgentView.Core.Logging;
using AgentView.Core.Time;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>
/// Dedicated background ingest thread (F17): polls events and transcripts on TimingConfig periods and hands IngestBatch
/// objects (with immutable cursor snapshots, F3 applied-cursor rule) to the UI through a single-producer single-consumer
/// channel. SetPaused(true) is synchronous: once it returns the worker no longer touches the reader or scanner.
/// </summary>
public sealed class IngestWorker
{
    private const string LogCategory = "Ingest";

    private readonly EventReader _events;
    private readonly TranscriptScanner _transcripts;
    private readonly IClockSource _clock;
    private readonly long _eventsPeriodMs;
    private readonly long _transcriptsPeriodMs;
    private readonly long _treeWalkPeriodMs;
    private readonly Channel<IngestBatch> _channel;
    private readonly CancellationTokenSource _stop = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly ManualResetEventSlim _parked = new(false);
    private readonly HashSet<string> _knownSids = new(StringComparer.Ordinal);
    private readonly HashSet<string> _knownUnits = new(StringComparer.Ordinal);
    private readonly AgentWatch? _agents;
    private Thread? _thread;
    private volatile bool _probeDeferred = true;
    private volatile bool _pauseRequested;
    private long _nextEventsMono = long.MinValue;
    private long _nextTranscriptsMono = long.MinValue;
    private long _nextTreeWalkMono = long.MinValue;
    private EventCursor? _lastSentCursor;

    /// <summary>Creates the worker; periods come from timing.poll (events, transcripts/dir mtime, tree walk).</summary>
    public IngestWorker(EventReader events, TranscriptScanner transcripts, IClockSource clock, TimingConfig timing,
                        AgentWatch? agents = null)
    {
        _agents = agents;
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(transcripts);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(timing);
        _events = events;
        _transcripts = transcripts;
        _clock = clock;
        _eventsPeriodMs = Seconds(timing.Poll.EventsSec);

        // Directory mtime stats run inside every transcript poll, so the faster of the two periods drives both.
        _transcriptsPeriodMs = Math.Min(Seconds(timing.Poll.TranscriptsSec), Seconds(timing.Poll.DirMtimeSec));
        _treeWalkPeriodMs = Seconds(timing.Poll.TreeWalkSec);
        _lastSentCursor = events.Cursor;
        _channel = Channel.CreateUnbounded<IngestBatch>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
    }

    /// <summary>Single consumer side (UI loop).</summary>
    public ChannelReader<IngestBatch> Reader => _channel.Reader;

    /// <summary>Starts the background thread (IsBackground = true). Calling it twice throws.</summary>
    public void Start()
    {
        if (_thread is not null)
        {
            throw new InvalidOperationException("IngestWorker is already started.");
        }

        _thread = new Thread(Loop) { IsBackground = true, Name = "agentview-ingest" };
        _thread.Start();
    }

    /// <summary>Stops the thread, waits for it to exit and completes the channel.</summary>
    public void Stop()
    {
        _stop.Cancel();
        _wake.Set();
        _thread?.Join();
        _channel.Writer.TryComplete();
    }

    /// <summary>
    /// true: blocks until the in-flight poll ends and the worker is parked (gate closed, cursors frozen). false: resumes.
    /// Safe before Start (then it only sets the flag).
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (paused)
        {
            _pauseRequested = true;
            _wake.Set();
            Thread? thread = _thread;
            if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
            {
                WaitHandle.WaitAny(new[] { _parked.WaitHandle, _stop.Token.WaitHandle });
            }

            return;
        }

        _parked.Reset();
        _probeDeferred = true;
        _pauseRequested = false;
        _wake.Set();
    }

    /// <summary>
    /// One scheduling step (test entry point): runs whichever polls are due by the monotonic clock and writes one batch
    /// when anything was read or a cursor moved. Returns true when a batch was written.
    /// </summary>
    internal bool PollOnce()
    {
        long mono = _clock.MonoMs();
        long wall = _clock.WallMs();
        IReadOnlyList<HookEvent> events = Array.Empty<HookEvent>();
        ScanBatch? scan = null;
        var exits = new List<AgentExit>();
        IReadOnlyList<string> brokenSids = Array.Empty<string>();
        bool eventPolled = mono >= _nextEventsMono;
        if (eventPolled)
        {
            _nextEventsMono = mono + _eventsPeriodMs;
            events = _events.Poll();
            brokenSids = _events.TakeBrokenSids();
            WatchNewSessions(events);
            if (_agents is not null)
            {
                foreach (HookEvent ev in events.OrderBy(e => e.Ts))
                {
                    _agents.Observe(ev.Sid, ev.Ancestors, ev.HostPid, ev.Ts);
                }

                if (_probeDeferred)
                {
                    _probeDeferred = false;
                    exits.AddRange(_agents.ProbeDeferred(wall));
                }

                exits.AddRange(_agents.Poll(wall));
            }
        }

        if (mono >= _nextTranscriptsMono)
        {
            bool fullWalk = mono >= _nextTreeWalkMono;
            _nextTranscriptsMono = mono + _transcriptsPeriodMs;
            if (fullWalk)
            {
                _nextTreeWalkMono = mono + _treeWalkPeriodMs;
            }

            scan = _transcripts.Poll(wall, fullWalk);
        }

        EventCursor cursor = _events.Cursor;
        EventCursor? cursorAfter = Equals(cursor, _lastSentCursor) ? null : cursor;
        TranscriptState? stateAfter = _transcripts.HasChanges ? _transcripts.ExportState() : null;
        scan ??= EmptyScan();
        if (brokenSids.Count > 0)
        {
            scan = scan with { Faults = (scan.Faults ?? Array.Empty<ParseFault>()).Concat(brokenSids.Select(s => new ParseFault(s, null))).ToList() };
        }

        bool hasContent = events.Count > 0 || scan.Deltas.Count > 0 || scan.Signals.Count > 0 || scan.CwdSeen.Count > 0
                          || scan.Headless.Count > 0 || cursorAfter is not null || stateAfter is not null
                          || exits.Count > 0 || scan.Faults is not null || scan.Starts is not null || scan.AskContents is not null;
        if (!hasContent)
        {
            return false;
        }

        _lastSentCursor = cursor;
        return _channel.Writer.TryWrite(new IngestBatch(scan, events, cursorAfter, stateAfter,
            exits.Count == 0 ? null : exits, eventPolled));
    }

    /// <summary>Milliseconds until the next due poll by the monotonic clock (at least 0).</summary>
    internal long DelayUntilNextMs()
    {
        long mono = _clock.MonoMs();
        long next = Math.Min(_nextEventsMono, _nextTranscriptsMono);
        return Math.Max(0, next - mono);
    }

    private static long Seconds(int sec) => Math.Max(1, sec) * 1000L;

    private static ScanBatch EmptyScan() => new(
        Array.Empty<TokenDelta>(),
        Array.Empty<TranscriptSignal>(),
        new Dictionary<string, string>(),
        new Dictionary<string, bool>());

    private void WatchNewSessions(IReadOnlyList<HookEvent> events)
    {
        // F1 discovery (1) and (4): the first event of a sid, and SubagentStart, add the transcript to the watch list.
        foreach (HookEvent ev in events)
        {
            if (ev.Sid.Length == 0)
            {
                continue;
            }

            if (_knownSids.Add(ev.Sid))
            {
                _transcripts.WatchSession(ev.Sid);
            }

            if (ev.Aid is { Length: > 0 } aid && _knownUnits.Add(ev.Sid + "/" + aid))
            {
                _transcripts.WatchSubagent(ev.Sid, aid);
            }
        }
    }

    private void Loop()
    {
        CancellationToken token = _stop.Token;
        WaitHandle[] waits = { token.WaitHandle, _wake };
        while (!token.IsCancellationRequested)
        {
            if (_pauseRequested)
            {
                _parked.Set();
                WaitHandle.WaitAny(waits);
                continue;
            }

            try
            {
                PollOnce();
            }
            catch (Exception ex)
            {
                // An unhandled exception on this thread would end the process; log the type only (no paths, R12).
                AppLog.Write(LogLevel.Error, LogCategory, "Ingest poll failed: " + ex.GetType().Name);
            }

            if (_pauseRequested || token.IsCancellationRequested)
            {
                continue;
            }

            long delay = Math.Clamp(DelayUntilNextMs(), 1, int.MaxValue);
            WaitHandle.WaitAny(waits, TimeSpan.FromMilliseconds(delay));
        }
    }
}
