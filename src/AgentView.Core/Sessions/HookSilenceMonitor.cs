using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Sessions;

/// <summary>R46 / F16: tells "the hooks are installed but silent" apart from "nothing is happening".
/// Session handshake: a main transcript read from offset 0 after the install must be followed by a hook event for that sid.
/// Activity match: a finished tool (ToolClose) must be followed by a hook event not older than its ToolOpen.
/// Pre-install hint: sessions with transcript activity but no hook event and a start before the install. Times are wall-clock ms (R6);
/// verdicts are given only right after an event poll (so a resumed laptop does not judge with stale input) or, as a fallback, at
/// deadline + 2 × poll.events_sec. Session ids live in memory only and never reach logs or saves (R12). UI thread only.</summary>
public sealed class HookSilenceMonitor
{
    private const string SessionStartEvent = "SessionStart";

    private readonly long _handshakeWaitMs;
    private readonly long _activityMatchMs;
    private readonly long _fallbackMs;
    private readonly long _preInstallQuietMs;
    private readonly HashSet<string> _ignored;
    private readonly Dictionary<string, long> _armed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _armedAfterFailure = new(StringComparer.Ordinal);
    private readonly HashSet<string> _everArmed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _lastHookTs = new(StringComparer.Ordinal);
    private readonly HashSet<string> _sessionStarted = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _preInstall = new(StringComparer.Ordinal);
    private readonly HashSet<string> _headless = new(StringComparer.Ordinal);
    private readonly HashSet<string> _handshakeFailed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _activityFailed = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Sid, string? Aid, string Ref), long> _openTools = new();
    private readonly List<PendingMatch> _pending = new();
    private long? _installedAtMs;

    /// <summary>Creates a monitor from timing.json (handshake_wait_sec, activity_match_sec, poll.events_sec, off_duty_threshold_min).
    /// ignoredSids are self-test session ids that are never hook events of a real session (default: "selftest").</summary>
    public HookSilenceMonitor(TimingConfig timing, IEnumerable<string>? ignoredSids = null)
    {
        ArgumentNullException.ThrowIfNull(timing);
        _handshakeWaitMs = timing.HandshakeWaitSec * 1_000L;
        _activityMatchMs = timing.ActivityMatchSec * 1_000L;
        _fallbackMs = 2 * timing.Poll.EventsSec * 1_000L;
        _preInstallQuietMs = timing.OffDutyThresholdMin * 60_000L;
        _ignored = new HashSet<string>(ignoredSids ?? new[] { "selftest" }, StringComparer.Ordinal);
    }

    /// <summary>The install time from install_state.json; null = unknown, which treats every newly started session as pre-install.</summary>
    public void SetInstalledAt(long? installedAtMs) => _installedAtMs = installedAtMs;

    /// <summary>Feeds one ingest round: hook events first (they ack and resolve), then the scan (starts arm, tools register),
    /// then the verdicts. afterEventPoll = this call follows an event poll that really ran (IngestBatch.EventPolled).</summary>
    public void Observe(IReadOnlyList<HookEvent> events, ScanBatch? scan, long nowMs, bool afterEventPoll)
    {
        ArgumentNullException.ThrowIfNull(events);
        foreach (HookEvent ev in events)
        {
            ObserveHook(ev);
        }

        if (scan != null)
        {
            ObserveScan(scan, nowMs);
        }

        Judge(nowMs, afterEventPoll);
    }

    /// <summary>Fallback judging when no event poll arrives (nothing to read means no batch) and expiry of quiet pre-install sessions.</summary>
    public void Tick(long nowMs)
    {
        Judge(nowMs, afterEventPoll: false);
        foreach (string sid in _preInstall.Where(p => nowMs - p.Value >= _preInstallQuietMs).Select(p => p.Key).ToList())
        {
            _preInstall.Remove(sid);
        }
    }

    /// <summary>The install gate closed: waiting items are dropped because the cursors stop (R46).</summary>
    public void GateClosed()
    {
        _armed.Clear();
        _armedAfterFailure.Clear();
        _pending.Clear();
        _openTools.Clear();
    }

    /// <summary>Current report.</summary>
    public HookSilenceView View() => new(_handshakeFailed.Count > 0, _activityFailed.Count > 0, _preInstall.Count > 0);

    private void ObserveHook(HookEvent ev)
    {
        if (ev.Sid.Length == 0 || _ignored.Contains(ev.Sid))
        {
            return;
        }

        _lastHookTs[ev.Sid] = _lastHookTs.TryGetValue(ev.Sid, out long last) ? Math.Max(last, ev.Ts) : ev.Ts;
        bool start = string.Equals(ev.Ev, SessionStartEvent, StringComparison.Ordinal);
        if (start)
        {
            _sessionStarted.Add(ev.Sid);
        }

        if (_armed.Remove(ev.Sid) && start && _armedAfterFailure.GetValueOrDefault(ev.Sid))
        {
            ClearFailures();
        }

        _armedAfterFailure.Remove(ev.Sid);
        _preInstall.Remove(ev.Sid);
        _handshakeFailed.Remove(ev.Sid);
        _activityFailed.Remove(ev.Sid);
        _pending.RemoveAll(p => p.Sid == ev.Sid && p.OpenTs <= ev.Ts);
    }

    private void ObserveScan(ScanBatch scan, long nowMs)
    {
        foreach (KeyValuePair<string, bool> pair in scan.Headless)
        {
            if (pair.Value)
            {
                _headless.Add(pair.Key);
            }
            else
            {
                _headless.Remove(pair.Key);
            }
        }

        foreach (TranscriptStart start in scan.Starts ?? Array.Empty<TranscriptStart>())
        {
            ObserveStart(start, nowMs);
        }

        var stopped = new HashSet<(string, string?, long)>(scan.Signals
            .Where(s => s.Kind is SignalKind.Denied or SignalKind.Interrupted)
            .Select(s => (s.Sid, s.Aid, s.Ts)));
        foreach (TranscriptSignal sig in scan.Signals)
        {
            if (sig.Sid.Length == 0 || _ignored.Contains(sig.Sid))
            {
                continue;
            }

            switch (sig.Kind)
            {
                case SignalKind.Activity:
                    ObserveActivity(sig.Sid, nowMs);
                    break;
                case SignalKind.ToolOpen:
                    _openTools[(sig.Sid, sig.Aid, sig.Ref ?? string.Empty)] = sig.Ts;
                    break;
                case SignalKind.ToolClose:
                    ObserveToolClose(sig, stopped, nowMs);
                    break;
            }
        }
    }

    private void ObserveStart(TranscriptStart start, long nowMs)
    {
        string sid = start.Sid;
        if (sid.Length == 0 || _ignored.Contains(sid) || _headless.Contains(sid))
        {
            return;
        }

        bool hookSeen = _lastHookTs.ContainsKey(sid);
        if (_installedAtMs is not long installed || start.FirstRecordTs < installed)
        {
            if (!hookSeen)
            {
                _preInstall[sid] = nowMs;
            }

            return;
        }

        _everArmed.Add(sid);
        if (hookSeen)
        {
            // The ack came before the file start (the usual order): the handshake already succeeded (R46, b13).
            if (_sessionStarted.Contains(sid))
            {
                ClearFailures();
            }

            return;
        }

        _armed[sid] = nowMs + _handshakeWaitMs;
        _armedAfterFailure[sid] = _handshakeFailed.Count + _activityFailed.Count > 0;
    }

    private void ObserveActivity(string sid, long nowMs)
    {
        if (_headless.Contains(sid) || _lastHookTs.ContainsKey(sid) || _everArmed.Contains(sid))
        {
            return;
        }

        // Transcript activity with no hook event and no handshake: the session predates the hooks (or its origin is unknown).
        _preInstall[sid] = nowMs;
    }

    private void ObserveToolClose(TranscriptSignal sig, HashSet<(string, string?, long)> stopped, long nowMs)
    {
        var key = (sig.Sid, sig.Aid, sig.Ref ?? string.Empty);
        if (!_openTools.Remove(key, out long openTs) || stopped.Contains((sig.Sid, sig.Aid, sig.Ts)))
        {
            return;
        }

        bool target = !_headless.Contains(sig.Sid) && (_everArmed.Contains(sig.Sid) || _lastHookTs.ContainsKey(sig.Sid));
        if (!target || (_lastHookTs.TryGetValue(sig.Sid, out long last) && last >= openTs))
        {
            return;
        }

        _pending.Add(new PendingMatch(sig.Sid, openTs, nowMs + _activityMatchMs));
    }

    private void Judge(long nowMs, bool afterEventPoll)
    {
        foreach (string sid in _armed.Where(p => Due(p.Value, nowMs, afterEventPoll)).Select(p => p.Key).ToList())
        {
            _armed.Remove(sid);
            _armedAfterFailure.Remove(sid);
            _handshakeFailed.Add(sid);
        }

        foreach (PendingMatch match in _pending.Where(p => Due(p.Deadline, nowMs, afterEventPoll)).ToList())
        {
            _pending.Remove(match);
            _activityFailed.Add(match.Sid);
        }
    }

    private bool Due(long deadline, long nowMs, bool afterEventPoll) =>
        nowMs >= deadline && (afterEventPoll || nowMs >= deadline + _fallbackMs);

    private void ClearFailures()
    {
        _handshakeFailed.Clear();
        _activityFailed.Clear();
    }

    private sealed record PendingMatch(string Sid, long OpenTs, long Deadline);
}
