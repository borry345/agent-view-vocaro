using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Catchup;
using AgentView.Core.Contracts;
using AgentView.Core.Io;
using AgentView.Core.Logging;
using AgentView.Core.Sessions;
using AgentView.Core.Time;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// Assembler of the game (TECH 5.2): wires SessionTracker and Assigner to Economy, CharacterSim and Chronicle, applies ingest
/// batches in the F1 same-tick order with the K1 hold queue, collects F12 turn buckets, runs the game tick and owns the
/// catch-up call (CatchupRunner) at startup and gate reopen. The UI draws Snapshot() only. UI thread only, no locking.
/// </summary>
public sealed class Engine
{
    private static readonly IReadOnlyDictionary<string, object> NoParams = new Dictionary<string, object>();

    private readonly GameData _data;
    private readonly SaveModel _save;
    private readonly IEventSource _events;
    private readonly ITranscriptSource _transcripts;
    private readonly ISaveFlusher _flusher;
    private readonly Chatter _chatter;
    private readonly Dictionary<string, TurnBucket> _buckets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _cwdOf = new(StringComparer.Ordinal);
    private readonly PendingDeltas _pending = new();
    private readonly long _thresholdMs;
    private readonly long _graceMs;
    private readonly long _closeFallbackMs;
    private readonly long _chatShowMs;
    private readonly long _overlayMs;
    private readonly List<ClosedSessionView> _recentlyClosed = new();
    private readonly List<SessionEffect> _effects = new();
    private readonly Dictionary<string, AskContent> _asks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _sessionTokens = new(StringComparer.Ordinal);
    private readonly HookSilenceMonitor _hookSilence;
    private readonly long _completeEffectMs;
    private Clocks _clocks;
    private Reaction? _lastReaction;
    private string? _lastReactionCharId;
    private ChatLine? _chat;
    private long _chatAtMono;
    private long _now;
    private bool _dirty;

    /// <summary>Builds the game state over save (the same instance is mutated) and keeps the ingest sources and the save flusher
    /// for catch-up. rng is the only random source (recruit gacha, gift placement, chatter).</summary>
    public Engine(GameData data, SaveModel save, Paths paths, IEventSource events, ITranscriptSource transcripts,
                  ISaveFlusher flusher, Random rng, IReadOnlyCollection<string>? recruitable = null, bool capByDorm = true)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        ArgumentNullException.ThrowIfNull(paths);
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _transcripts = transcripts ?? throw new ArgumentNullException(nameof(transcripts));
        _flusher = flusher ?? throw new ArgumentNullException(nameof(flusher));
        ArgumentNullException.ThrowIfNull(rng);

        var roster = new Roster(data, save, recruitable);
        var economy = new Economy(data, save, roster, rng, capByDorm);
        var characters = new CharacterSim(data, save);
        var chronicle = new Chronicle(data, save, paths.ChroniclePath);
        var sessions = new SessionTracker(data.HookMapping, data.Timing);
        var assigner = new Assigner(roster.Assignable(), save.Favorites, save.FolderRegulars);
        State = new GameState(save, data, sessions, assigner, economy, roster, characters, chronicle);
        characters.StageUp += OnStageUp;
        _chatter = new Chatter(data.Chatter, rng);
        _thresholdMs = data.Timing.OffDutyThresholdMin * 60_000L;
        _graceMs = data.Timing.PostStopGraceSec * 1_000L;

        // PM decision 8: the worker sends no empty batches, so a closing turn also settles from Tick once two transcript poll
        // periods have passed after Stop + G (at least one poll has started and finished by then).
        _closeFallbackMs = _graceMs + (2L * data.Timing.Poll.TranscriptsSec * 1_000L);
        _chatShowMs = data.Chronicle.Subtitle.DisplaySec * 1_000L;
        _overlayMs = data.Timing.OffDutyCardMin * 60_000L;
        _completeEffectMs = data.Timing.CompleteEffectSec * 1_000L;
        _hookSilence = new HookSilenceMonitor(data.Timing);
        _clocks = NewClocks();
        _now = save.FirstRunMs;
    }

    /// <summary>Game state shared with CatchupRunner.</summary>
    internal GameState State { get; }

    /// <summary>Token deltas waiting in the K1 hold queue (diagnostics and tests).</summary>
    internal int PendingDeltaCount => _pending.Count;

    /// <summary>Wall time Engine currently uses as "now" (last Tick, Startup, GateClosed, GateReopened or onboarding).</summary>
    internal long NowMs => _now;

    /// <summary>Startup catch-up: clamps future save times (F19), runs CatchupRunner.Run with the constructor's sources, clears
    /// gate_closed_at and marks the save dirty. Returns the catch-up report.</summary>
    public CatchupReport Startup(long now) => RunCatchup(now);

    /// <summary>Install time from install_state.json for the hook-silence monitor (R46); the App calls it at start and after
    /// (re)install. Engine does not know the Installer.</summary>
    public void SetHookInstalledAt(long? installedAtMs) => _hookSilence.SetInstalledAt(installedAtMs);

    /// <summary>
    /// Applies one ingest batch (F1 K1 order): (1) events stably sorted by ts, each through ApplyEvent(Live) and its
    /// Closed/Opened handled as OnClosed -> FillVacancies -> OnOpened(LiveNew); (2) transcript signals the same way; (3) deltas:
    /// open sessions credit through R5 now, unopened sessions wait in the hold queue; (4) closing turns settle when the batch's
    /// poll started at or after Stop + G; (5) applied cursor snapshots move into save.ingest; (6) MarkDirty. Batches that arrive
    /// while the gate is closed are applied too (F17).
    /// </summary>
    public void Ingest(IngestBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ScanBatch scan = batch.Scan;
        foreach (HookEvent ev in batch.Events.OrderBy(e => e.Ts))
        {
            Process(State.Sessions.ApplyEvent(ev, ApplyMode.Live), scan);
        }

        // After events, before signals: first-seen cwd and headless flags (headless turn-end fallback, N22 cwd fixing).
        if (scan.CwdSeen.Count > 0 || scan.Headless.Count > 0)
        {
            State.Sessions.ObserveScan(scan.CwdSeen, scan.Headless);
            foreach (string sid in scan.CwdSeen.Keys)
            {
                if (State.Assignments.ContainsKey(sid))
                {
                    State.FillLinkCwd(sid, CwdFor(sid, scan));
                }
            }
        }

        if (scan.Signals.Count > 0)
        {
            List<TranscriptSignal> signals = scan.Signals.OrderBy(s => s.Ts).ToList();
            Process(State.Sessions.ApplySignals(signals, ApplyMode.Live), scan);
        }

        if (scan.Faults is { Count: > 0 })
        {
            State.Sessions.ApplyFaults(scan.Faults, _now);
        }

        if (batch.AgentExits is { Count: > 0 })
        {
            Process(State.Sessions.ApplyAgentExits(batch.AgentExits, _now), scan);
        }

        ObserveBandRuntime(batch);

        var ready = new List<TokenDelta>();
        var lateClosed = new List<TokenDelta>();
        foreach (TokenDelta delta in scan.Deltas)
        {
            if (State.Assignments.ContainsKey(delta.Sid))
            {
                ready.Add(delta);
            }
            else if (State.Assigner.IsReal(delta.Sid, delta.Ts))
            {
                // Late read of a closed session's final messages: currency only, the turn was settled at close.
                lateClosed.Add(delta);
            }
            else
            {
                _pending.Add(delta, _now);
            }
        }

        ApplyDeltas(ready);
        if (lateClosed.Count > 0)
        {
            State.Economy.CreditTokens(lateClosed, State.Assigner.IsReal);
        }

        long pollStart = batch.TranscriptAfter?.LastIngestMs ?? _now;
        foreach ((string sid, TurnBucket bucket) in _buckets.ToList())
        {
            if (bucket.ClosingStopTs is long stop && pollStart >= stop + _graceMs)
            {
                AddXp(sid, bucket.FinishClosing());
            }
        }

        if (batch.EventCursorAfter is not null)
        {
            _save.Ingest.EventCursor = batch.EventCursorAfter;
        }

        if (batch.TranscriptAfter is TranscriptState after)
        {
            _save.Ingest.TranscriptCursors = new Dictionary<string, FileCursor>(after.Cursors, StringComparer.Ordinal);
            _save.Ingest.SeenIds = new Dictionary<string, SeenIdEntry>(after.SeenIds, StringComparer.Ordinal);
            _save.Ingest.LastIngestMs = after.LastIngestMs;
        }

        _flusher.MarkDirty(_now);
        _dirty = false;
    }

    /// <summary>
    /// Game tick: simulation increment from Clocks (0 on gaps and while the gate is closed), sim clock and non-decreasing game
    /// day, future-time clamps (F19), session thresholds (handled like ingest changes), dorm upgrade completion, gauges, link
    /// and hold-queue expiry, chatter and subtitles. While the gate is closed only clocks and subtitles advance.
    /// </summary>
    public void Tick(long wallMs, long monoMs)
    {
        _now = wallMs;
        TickDelta delta = _clocks.Tick(wallMs, monoMs);
        bool gateClosed = _save.GateClosedAt is not null;
        long simMs = gateClosed ? 0 : delta.SimMs;
        if (simMs > 0)
        {
            _save.SimClockMs += simMs;
            _dirty = true;
        }

        long day = _clocks.GameDay(wallMs);
        if (day > _save.LastGameDay)
        {
            _save.LastGameDay = day;
            _dirty = true;
        }

        _dirty |= ClampFutureTimes(wallMs);
        if (!gateClosed)
        {
            Process(State.Sessions.Tick(wallMs), null);
            _effects.RemoveAll(e => e.Effect.UntilMs <= wallMs);
            SettleOverdueTurns(wallMs);
            CheckUpgrade(wallMs);
            State.Characters.SimTick(simMs, UnitStatesWithChars(), State.Economy.Comfort());
            _dirty |= State.ExpireLinks(wallMs) > 0;
            _recentlyClosed.RemoveAll(c => c.ClosedAtMs + _overlayMs <= wallMs);
            _pending.Expire(wallMs, _thresholdMs);
            _dirty |= State.Characters.PruneCheerCooldowns(wallMs) > 0;
            ChatLine? line = _chatter.Tick(monoMs, VisibleChars(), State.Characters.StageOf);
            if (line is not null)
            {
                _chat = line;
                _chatAtMono = monoMs;
            }
            else if (_chat is not null && monoMs - _chatAtMono >= _chatShowMs)
            {
                _chat = null;
            }
        }

        _hookSilence.Tick(wallMs);
        State.Chronicle.Subtitles.Tick(monoMs);
        if (_dirty)
        {
            _flusher.MarkDirty(wallMs);
            _dirty = false;
        }
    }

    /// <summary>Runs one UI command (see CommandKinds). User failures come back as TxResult(Ok: false, ReasonKey); interaction
    /// reactions are exposed through Snapshot().LastReaction. Commands aimed at the null character or a non-member are refused.
    /// The decision is the same Validate step that Preview runs.</summary>
    public TxResult Command(Command cmd)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        _lastReaction = null;
        _lastReactionCharId = null;
        TxResult check = Validate(cmd);
        if (!check.Ok)
        {
            return check;
        }

        long now = _now;
        TxResult result = cmd.Kind switch
        {
            CommandKinds.Talk => React(cmd.CharId!, State.Characters.Talk(cmd.CharId!, now)),
            CommandKinds.Pet => React(cmd.CharId!, State.Characters.Pet(cmd.CharId!, now)),
            CommandKinds.Snack => SnackCommand(cmd, now),
            CommandKinds.Gift => GiftItemCommand(cmd, now),
            CommandKinds.GiftFurniture => GiftFurnitureCommand(cmd, now),
            CommandKinds.Cheer => CheerCommand(cmd, now),
            CommandKinds.Assign => AssignCommand(cmd, now),
            CommandKinds.Rename => RenameCommand(cmd, now),
            CommandKinds.Favorite => FavoriteCommand(cmd, now),
            CommandKinds.BuyFurniture => BuyFurnitureCommand(cmd, now),
            CommandKinds.BuyItem => State.Economy.BuyItem(cmd.TargetId!, cmd.Quantity),
            CommandKinds.Recruit => RecruitCommand(cmd, now),
            CommandKinds.StartUpgrade => State.Economy.StartUpgrade(now),
            CommandKinds.Place => State.Economy.Place(cmd.TargetId!, cmd.Slot!),
            CommandKinds.Unplace => State.Economy.Unplace(cmd.TargetId!),
            _ => new TxResult(false, ReasonKeys.UnknownCommand, 0),
        };

        if (result.Ok)
        {
            _flusher.MarkDirty(now);
        }

        return result;
    }

    /// <summary>
    /// Returns what Command would decide for cmd (Ok, ReasonKey, Cost) without changing the save, the chronicle, the reaction or
    /// the random sequence (TA5-1 disabled reasons). Interactions that are accepted but end in a refuse/full/invalid reaction
    /// preview as Ok, exactly like Command; Cost is the amount Command would charge when the action is accepted.
    /// </summary>
    public TxResult Preview(Command cmd)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        return Validate(cmd);
    }

    // Shared decision step of Command and Preview. Every branch only reads state (Economy/CharacterSim Can*/Check* methods).
    private TxResult Validate(Command cmd) => cmd.Kind switch
    {
        CommandKinds.Talk or CommandKinds.Pet or CommandKinds.Favorite => Member(cmd),
        CommandKinds.Snack => Member(cmd) is { Ok: false } notMember ? notMember : State.Economy.CanPaySnack(),
        CommandKinds.Gift => CanGiftItem(cmd),
        CommandKinds.GiftFurniture => !State.Roster.IsActiveMember(cmd.CharId) || cmd.TargetId is null
            ? new TxResult(false, ReasonKeys.GiftNotAllowed, 0)
            : State.Economy.CanGiftFurniture(cmd.TargetId),
        CommandKinds.Cheer => FindCheerUnit(cmd, out _, out _),
        CommandKinds.Assign => cmd.TargetId is not null && State.Assignments.ContainsKey(cmd.TargetId)
                               && State.Roster.Assignable().Any(a => a.CharId == cmd.CharId)
            ? new TxResult(true, null, 0)
            : Invalid(),
        CommandKinds.Rename => !State.Roster.IsActiveMember(cmd.CharId) || cmd.Text is null
            ? Invalid()
            : State.Characters.CheckRename(cmd.CharId!, cmd.Text),
        CommandKinds.BuyFurniture => cmd.TargetId is null ? Invalid() : State.Economy.CanBuyFurniture(cmd.TargetId),
        CommandKinds.BuyItem => cmd.TargetId is null ? Invalid() : State.Economy.CanBuyItem(cmd.TargetId, cmd.Quantity),
        CommandKinds.Recruit => State.Economy.CanRecruit(cmd.TargetId),
        CommandKinds.StartUpgrade => State.Economy.CanStartUpgrade(),
        CommandKinds.Place => cmd.TargetId is null || cmd.Slot is null ? Invalid() : State.Economy.CanPlace(cmd.TargetId, cmd.Slot),
        CommandKinds.Unplace => cmd.TargetId is null ? Invalid() : State.Economy.CanUnplace(cmd.TargetId),
        _ => new TxResult(false, ReasonKeys.UnknownCommand, 0),
    };

    private TxResult Member(Command cmd) => State.Roster.IsActiveMember(cmd.CharId) ? new TxResult(true, null, 0) : Invalid();

    private TxResult CanGiftItem(Command cmd)
    {
        if (!State.Roster.IsActiveMember(cmd.CharId) || cmd.TargetId is null
            || !_data.Items.Items.Any(i => i.Id == cmd.TargetId) || State.Economy.ItemCount(cmd.TargetId) < 1)
        {
            return new TxResult(false, ReasonKeys.GiftNotAllowed, 0);
        }

        return new TxResult(true, null, 0);
    }

    // Finds the unit whose R9 instance id is cmd.TargetId among open real sessions; it must be working.
    private TxResult FindCheerUnit(Command cmd, out string? instanceId, out string? charId)
    {
        instanceId = null;
        charId = null;
        if (cmd.TargetId is null)
        {
            return Invalid();
        }

        foreach (SessionView view in State.Sessions.View())
        {
            if (!State.Assignments.TryGetValue(view.Sid, out Assignment? assignment) || assignment.CharId is null)
            {
                continue;
            }

            foreach (UnitStateView unit in view.Units)
            {
                string id = unit.Aid is null
                    ? UnitIds.MainInstanceId(view.Sid, assignment.AssignSeq)
                    : UnitIds.SubInstanceId(view.Sid, unit.Aid);
                if (id != cmd.TargetId)
                {
                    continue;
                }

                if (UnitStateOf(view, unit) != UnitState.Working)
                {
                    return new TxResult(false, ReasonKeys.CheerNotWorking, 0);
                }

                instanceId = id;
                charId = assignment.CharId;
                return new TxResult(true, null, 0);
            }
        }

        return Invalid();
    }

    private TxResult React(string charId, Reaction reaction)
    {
        _lastReaction = reaction;
        _lastReactionCharId = charId;
        return new TxResult(true, null, 0);
    }

    private TxResult AssignCommand(Command cmd, long now)
    {
        foreach (Assignment assignment in State.Assigner.Reassign(cmd.TargetId!, cmd.CharId!, now))
        {
            _buckets.Remove(assignment.Sid);
            State.OnAssigned(assignment, CwdFor(assignment.Sid, null));
        }

        return new TxResult(true, null, 0);
    }

    private TxResult SnackCommand(Command cmd, long now)
    {
        Reaction reaction = State.Characters.Snack(cmd.CharId!, now);
        React(cmd.CharId!, reaction);
        return reaction.Kind is ReactionKind.Normal or ReactionKind.Like ? State.Economy.PaySnack() : new TxResult(true, null, 0);
    }

    private TxResult GiftItemCommand(Command cmd, long now)
    {
        Reaction reaction = State.Characters.Gift(cmd.CharId!, cmd.TargetId!, now);
        React(cmd.CharId!, reaction);
        return reaction.Kind == ReactionKind.Full ? new TxResult(true, null, 0) : State.Economy.ConsumeItem(cmd.TargetId!);
    }

    private TxResult GiftFurnitureCommand(Command cmd, long now)
    {
        TxResult result = State.Economy.GiftFurniture(cmd.TargetId!, cmd.CharId!);
        if (result.Ok)
        {
            React(cmd.CharId!, State.Characters.Gift(cmd.CharId!, cmd.TargetId!, now));
        }

        return result;
    }

    private TxResult CheerCommand(Command cmd, long now)
    {
        TxResult found = FindCheerUnit(cmd, out string? instanceId, out string? charId);
        if (!found.Ok)
        {
            return found;
        }

        return React(charId!, State.Characters.Cheer(instanceId!, charId!, now));
    }

    private TxResult RenameCommand(Command cmd, long now)
    {
        string charId = cmd.CharId!;
        string oldName = State.Roster.DisplayNameOf(charId);
        TxResult result = State.Characters.Rename(charId, cmd.Text!);
        if (result.Ok)
        {
            State.Chronicle.Record(ChronicleType.Rename, now, charId, new Dictionary<string, object>
            {
                [Chronicle.ParamCharName] = oldName,
                [Chronicle.ParamName] = State.Roster.DisplayNameOf(charId),
            });
        }

        return result;
    }

    private TxResult FavoriteCommand(Command cmd, long now)
    {
        State.Characters.ToggleFavorite(cmd.CharId!, now);
        return new TxResult(true, null, 0);
    }

    private TxResult BuyFurnitureCommand(Command cmd, long now)
    {
        TxResult result = State.Economy.BuyFurniture(cmd.TargetId!);
        if (result.Ok)
        {
            State.Chronicle.Record(ChronicleType.FurnitureBuy, now, null,
                                   new Dictionary<string, object> { ["furniture"] = cmd.TargetId! });
        }

        return result;
    }

    private TxResult RecruitCommand(Command cmd, long now)
    {
        TxResult result = State.Economy.Recruit(cmd.TargetId, now);
        if (!result.Ok || State.Economy.LastRecruited is not string recruited)
        {
            return result;
        }

        State.Characters.EnsureState(recruited);
        State.Assigner.SetAssignable(State.Roster.Assignable());
        State.Chronicle.Record(ChronicleType.Recruit, now, recruited, NoParams);
        FillVacancies(now);
        return result;
    }

    /// <summary>Read-only model for the UI: currency, dorm, roster, sessions, assignments, favorites, upgrade, per-character
    /// gauges (orphans excluded), furniture (orphan definitions excluded), snack stock, the subtitle shown now, the current
    /// chatter line, the last interaction reaction and the displayed game day.</summary>
    public BandModel Snapshot()
    {
        DormUpgrade? upgrade = _save.Dorm.Upgrade;
        CharacterSim sim = State.Characters;
        var characters = State.Roster.Members().Select(m =>
        {
            SaveCharacterState gauges = sim.EnsureState(m.CharId);
            return new CharacterView(m.CharId, State.Roster.DisplayNameOf(m.CharId), m.SkinId, gauges.Mood,
                                     sim.MoodBandOfChar(m.CharId), gauges.Affection, sim.StageOf(m.CharId),
                                     gauges.Affection >= _data.Affection.Max, gauges.Xp);
        }).ToList();
        var furniture = _save.Furniture
            .Where(f => !Economy.IsOrphanFurniture(f.DefId, _data))
            .Select(f => new FurnitureView(f.Iid, f.DefId, f.Placed, f.OwnerChar, f.IsDefault))
            .ToList();
        string? subtitle = State.Chronicle.Subtitles.Current;
        return new BandModel(
            _save.Economy.Balance,
            _save.Dorm.Grade,
            State.Economy.Comfort(),
            State.Roster.Members(),
            State.Sessions.View(),
            State.Assignments.Values.OrderBy(a => a.Sid, StringComparer.Ordinal).ToList(),
            _save.Favorites.Select(f => f.CharId).ToList(),
            _save.Settings.SortKey,
            upgrade?.ToGrade,
            upgrade is null ? null : upgrade.StartedAtMs + upgrade.DurationMs,
            characters,
            furniture,
            new Dictionary<string, long>(_save.Items, StringComparer.Ordinal),
            subtitle is null ? Array.Empty<string>() : new[] { subtitle },
            _chat,
            _lastReaction,
            _lastReactionCharId,
            Math.Max(1, _save.LastGameDay),
            _recentlyClosed.OrderBy(c => c.ClosedAtMs).ThenBy(c => c.Sid, StringComparer.Ordinal).ToList(),
            State.Roster.Candidates(),
            _effects.ToList(),
            _save.OnLeave.ToList(),
            new Dictionary<string, AskContent>(_asks, StringComparer.Ordinal),
            new Dictionary<string, long>(_sessionTokens, StringComparer.Ordinal),
            _hookSilence.View());
    }

    // Runtime-only band inputs of one ingest round (not saved): hook-silence feed, ask contents, live token sums.
    private void ObserveBandRuntime(IngestBatch batch)
    {
        ScanBatch scan = batch.Scan;
        _hookSilence.Observe(batch.Events, scan, _now, batch.EventPolled);
        foreach (AskContent ask in scan.AskContents ?? Array.Empty<AskContent>())
        {
            _asks[AskKey(ask.Sid, ask.Aid)] = ask;
        }

        foreach (TranscriptSignal sig in scan.Signals.Where(s => s.Kind == SignalKind.AskClose))
        {
            string key = AskKey(sig.Sid, sig.Aid);
            if (_asks.TryGetValue(key, out AskContent? ask) && ask.ToolUseId == sig.Ref)
            {
                _asks.Remove(key);
            }
        }

        var open = State.Sessions.View().Select(v => v.Sid).ToHashSet(StringComparer.Ordinal);
        foreach (TokenDelta delta in scan.Deltas.Where(d => open.Contains(d.Sid)))
        {
            _sessionTokens[delta.Sid] = _sessionTokens.GetValueOrDefault(delta.Sid) + delta.Total;
        }
    }

    private static string AskKey(string sid, string? aid) => sid + "|" + (aid ?? string.Empty);

    private void DropRuntime(string sid)
    {
        _effects.RemoveAll(e => e.Sid == sid);
        _sessionTokens.Remove(sid);
        foreach (string key in _asks.Keys.Where(k => k.StartsWith(sid + "|", StringComparison.Ordinal)).ToList())
        {
            _asks.Remove(key);
        }
    }

    /// <summary>Records the gate close time (R6: simulation stops while closed).</summary>
    public void GateClosed(long now)
    {
        _now = now;
        _save.GateClosedAt = now;
        _hookSilence.GateClosed();
        _flusher.MarkDirty(now);
    }

    /// <summary>Gate reopen catch-up: same as Startup (CatchupRunner.Run), then gate_closed_at = null. Call only while the
    /// ingest worker is paused (F17).</summary>
    public CatchupReport GateReopened(long now) => RunCatchup(now);

    /// <summary>
    /// First run (TECH F16, not in 5.2 yet): sets first_run_ms and onboarded, starts the roster with miku, places the default
    /// furniture, records "join" and refreshes the assignable list. Baseline cursors stay with App/Ingest. No-op when onboarded.
    /// </summary>
    public void CompleteOnboarding(long now)
    {
        if (_save.Onboarded)
        {
            return;
        }

        _now = now;
        _save.FirstRunMs = now;
        _save.Onboarded = true;
        _clocks = NewClocks();
        string first = _data.Characters.Characters.Any(c => c.Id == "hatsune_miku") ? "hatsune_miku" : _data.Characters.Characters[0].Id;
        if (_save.Roster.Count == 0)
        {
            State.Roster.Add(first, now);
        }

        State.Characters.EnsureState(first);
        State.Economy.EnsureDefaultFurniture();
        State.Assigner.SetAssignable(State.Roster.Assignable());
        State.Chronicle.Record(ChronicleType.Join, now, first, NoParams);
        AppLog.Write(LogLevel.Info, Economy.LogCategory, "Onboarding completed.");
        _flusher.MarkDirty(now);
    }

    private CatchupReport RunCatchup(long now)
    {
        _now = now;
        ClampFutureTimes(now);
        State.Assigner.SetAssignable(State.Roster.Assignable());
        CatchupReport report = CatchupRunner.Run(State, _events, _transcripts, _flusher, now,
            (events, scan) => _hookSilence.Observe(events, scan, now, afterEventPoll: true));
        State.ScheduleOrphanLinkExpiry(now);
        _save.GateClosedAt = null;
        _flusher.MarkDirty(now);
        return report;
    }

    private Clocks NewClocks() =>
        new(_save.FirstRunMs, _save.LastGameDay, Math.Max(1, _data.Timing.GapThresholdSec) * 1_000L,
            Math.Max(1, _data.Timing.GameDayHours) * 3_600_000L);

    private void Process(IReadOnlyList<SessionChange> changes, ScanBatch? scan)
    {
        foreach (SessionChange change in changes)
        {
            switch (change.Kind)
            {
                case ChangeKind.Opened:
                    HandleOpened(change, scan);
                    break;
                case ChangeKind.Closed when change.Aid is null:
                    DropRuntime(change.Sid);
                    HandleClosed(change);
                    break;
                case ChangeKind.TurnEnd when change.Aid is null:
                    if (State.Assignments.ContainsKey(change.Sid))
                    {
                        long? settled = Bucket(change.Sid).BeginClose(change.Ts);
                        if (settled is long tokens)
                        {
                            AddXp(change.Sid, tokens);
                        }
                    }

                    break;
                case ChangeKind.TurnCompleted when change.Aid is null:
                    _effects.RemoveAll(e => e.Sid == change.Sid);
                    _effects.Add(new SessionEffect(change.Sid,
                        new CardEffect("complete", change.Ts, change.Ts + _completeEffectMs, change.Ts)));
                    break;
                case ChangeKind.FirstWait when change.Aid is null:
                    HandleFirstWait(change);
                    break;
            }
        }
    }

    private void HandleOpened(SessionChange change, ScanBatch? scan)
    {
        string sid = change.Sid;
        _recentlyClosed.RemoveAll(c => c.Sid == sid);
        if (State.Assignments.ContainsKey(sid))
        {
            return;
        }

        string cwd = CwdFor(sid, scan);
        Assignment assignment = State.Assigner.OnOpened(sid, cwd, change.Ts, AssignOrigin.LiveNew);
        AfterAssigned(assignment, cwd, change);
    }

    private void AfterAssigned(Assignment assignment, string cwd, SessionChange opened)
    {
        string sid = assignment.Sid;
        _buckets.Remove(sid);
        SessionLink? previous = _save.SessionLinks.GetValueOrDefault(sid);
        State.OnAssigned(assignment, cwd);
        if (ChronicleRules.ChronicleEligible(opened, assignment, previous))
        {
            State.Chronicle.Record(ChronicleType.SessionStart, opened.Ts, assignment.CharId, SidParams(sid));
            State.MarkStartRecorded(sid);
        }

        _dirty = true;
        ApplyDeltas(_pending.Take(sid));
    }

    private void HandleClosed(SessionChange change)
    {
        string sid = change.Sid;
        if (!State.Assignments.TryGetValue(sid, out Assignment? assignment))
        {
            return;
        }

        SessionLink? link = _save.SessionLinks.GetValueOrDefault(sid);
        bool recordEnd = ChronicleRules.ChronicleEligible(change, assignment, link);
        if (_buckets.Remove(sid, out TurnBucket? bucket))
        {
            AddXp(sid, bucket.FinishClosing());
            long open = bucket.TakeOpen();
            UnitState? previous = change.PrevState;
            if (previous is UnitState.Working or UnitState.Humming or UnitState.Bored)
            {
                AddXp(sid, open);
            }
        }

        if (assignment.CharId is not null)
        {
            State.Characters.OffDutyBonus(assignment.CharId);
            if (recordEnd)
            {
                State.Chronicle.Record(ChronicleType.SessionEnd, change.Ts, assignment.CharId, SidParams(sid));
            }
        }

        Release release = State.Assigner.OnClosed(sid, change.Ts);
        string? closedCwd = _cwdOf.GetValueOrDefault(sid);
        State.OnReleased(release, closedCwd);

        // Live closes only (catch-up closes never pass through here): kept for the off-duty overlay, not saved.
        _recentlyClosed.RemoveAll(c => c.Sid == sid);
        _recentlyClosed.Add(new ClosedSessionView(sid, assignment.CharId, closedCwd, change.Ts, change.ExitCause ?? ExitCause.Normal));
        _dirty = true;
        FillVacancies(change.Ts);
    }

    private void FillVacancies(long ts)
    {
        foreach (Assignment fill in State.Assigner.FillVacancies(ts))
        {
            var opened = new SessionChange(ChangeKind.Opened, fill.Sid, null, ts, UnitState.Working);
            AfterAssigned(fill, _cwdOf.GetValueOrDefault(fill.Sid) ?? string.Empty, opened);
        }
    }

    private void HandleFirstWait(SessionChange change)
    {
        if (!State.Assignments.TryGetValue(change.Sid, out Assignment? assignment))
        {
            return;
        }

        SessionLink? link = _save.SessionLinks.GetValueOrDefault(change.Sid);
        if (ChronicleRules.ChronicleEligible(change, assignment, link))
        {
            State.Chronicle.Record(ChronicleType.FirstWait, change.Ts, assignment.CharId, SidParams(change.Sid));
            State.MarkFirstWaitRecorded(change.Sid);
            _dirty = true;
        }
    }

    // Credits currency through R5 and adds the passing deltas of open sessions to their turn buckets.
    private void ApplyDeltas(IReadOnlyList<TokenDelta> deltas)
    {
        if (deltas.Count == 0)
        {
            return;
        }

        State.Economy.CreditTokens(deltas, State.Assigner.IsReal);
        foreach (TokenDelta delta in deltas)
        {
            if (State.Assignments.ContainsKey(delta.Sid) && State.Assigner.IsReal(delta.Sid, delta.Ts))
            {
                Bucket(delta.Sid).Add(delta.Ts, delta.Total);
            }
        }

        _dirty = true;
    }

    private void AddXp(string sid, long tokens)
    {
        if (tokens <= 0 || !State.Assignments.TryGetValue(sid, out Assignment? assignment) || assignment.CharId is null)
        {
            return;
        }

        State.Characters.AddTurnXp(assignment.CharId, tokens);
        _dirty = true;
    }

    private TurnBucket Bucket(string sid)
    {
        if (!_buckets.TryGetValue(sid, out TurnBucket? bucket))
        {
            bucket = new TurnBucket();
            _buckets[sid] = bucket;
        }

        return bucket;
    }

    // Session cwd = first observed value (SessionView.Cwd fixed by SessionTracker, else the batch's CwdSeen); "" when unknown.
    private string CwdFor(string sid, ScanBatch? scan)
    {
        if (_cwdOf.TryGetValue(sid, out string? known))
        {
            return known;
        }

        string? cwd = State.Sessions.View().FirstOrDefault(v => v.Sid == sid)?.Cwd;
        if (string.IsNullOrEmpty(cwd) && scan is not null && scan.CwdSeen.TryGetValue(sid, out string? seen))
        {
            cwd = seen;
        }

        if (string.IsNullOrEmpty(cwd))
        {
            return string.Empty;
        }

        _cwdOf[sid] = cwd;
        return cwd;
    }

    private void CheckUpgrade(long wallMs)
    {
        DormUpgrade? upgrade = _save.Dorm.Upgrade;
        int? grade = State.Economy.CheckUpgrade(wallMs);
        if (grade is not int newGrade || upgrade is null)
        {
            return;
        }

        long doneAt = Math.Min(wallMs, Math.Min(upgrade.StartedAtMs, wallMs) + upgrade.DurationMs);
        State.Chronicle.Record(ChronicleType.DormUpgrade, doneAt, null,
                               new Dictionary<string, object> { ["grade"] = newGrade });
        _dirty = true;
    }

    private void OnStageUp(string charId, int stage)
    {
        State.Chronicle.Record(ChronicleType.AffectionStageUp, _now, charId,
                               new Dictionary<string, object> { ["stage"] = stage });
        _dirty = true;
    }

    // F19: stored future times are clamped to now and written back (dorm upgrade start is clamped in Economy.CheckUpgrade).
    private bool ClampFutureTimes(long now)
    {
        bool changed = false;
        foreach (string key in _save.LastBigGiftMs.Where(p => p.Value > now).Select(p => p.Key).ToList())
        {
            _save.LastBigGiftMs[key] = now;
            changed = true;
        }

        foreach (string key in _save.CheerCooldowns.Where(p => p.Value > now).Select(p => p.Key).ToList())
        {
            _save.CheerCooldowns[key] = now;
            changed = true;
        }

        foreach (Dictionary<string, StreakState> actions in _save.Streaks.Values)
        {
            foreach (string action in actions.Where(p => p.Value.WindowStartMs > now).Select(p => p.Key).ToList())
            {
                actions[action] = actions[action] with { WindowStartMs = now };
                changed = true;
            }
        }

        if (_save.Dorm.Upgrade is DormUpgrade upgrade && upgrade.StartedAtMs > now)
        {
            _save.Dorm.Upgrade = upgrade with { StartedAtMs = now };
            changed = true;
        }

        return changed;
    }

    // Displayed state of a unit: the main unit uses SessionView.DisplayState ?? MainState (R1 display rule owned by
    // SessionTracker); sub units use their own state.
    private static UnitState UnitStateOf(SessionView view, UnitStateView unit) =>
        unit.Aid is null ? view.DisplayState ?? view.MainState : unit.State;

    // PM decision 8 fallback: settle closing turns once wall time is past Stop + G + two transcript poll periods.
    private void SettleOverdueTurns(long wallMs)
    {
        foreach ((string sid, TurnBucket bucket) in _buckets.ToList())
        {
            if (bucket.ClosingStopTs is long stop && wallMs >= stop + _closeFallbackMs)
            {
                AddXp(sid, bucket.FinishClosing());
            }
        }
    }

    private List<UnitStateView> UnitStatesWithChars()
    {
        var units = new List<UnitStateView>();
        foreach (SessionView view in State.Sessions.View())
        {
            string? charId = State.Assignments.TryGetValue(view.Sid, out Assignment? a) ? a.CharId : null;
            units.AddRange(view.Units.Select(u => u with { CharId = charId, State = UnitStateOf(view, u) }));
        }

        return units;
    }

    private List<string> VisibleChars() => State.Roster.Members().Select(m => m.CharId).ToList();

    private static TxResult Invalid() => new(false, ReasonKeys.InvalidTarget, 0);

    private static Dictionary<string, object> SidParams(string sid) => new() { [Chronicle.ParamSid] = sid };

    /// <summary>Diagnostic text for logs: counts only (no paths or cwd).</summary>
    public override string ToString() =>
        "Engine(open=" + State.Assignments.Count.ToString(CultureInfo.InvariantCulture)
        + ", pending=" + _pending.Count.ToString(CultureInfo.InvariantCulture) + ")";
}
