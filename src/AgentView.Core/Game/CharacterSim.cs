using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Names;
using AgentView.Core.Time;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// F8 boredom gauge, F9 affection and targeted interactions, F12 xp, R15 mood bands. Gauges live in save.characters; time
/// changes use simulation milliseconds, streak windows and cooldowns use wall milliseconds. UI thread only.
/// </summary>
public sealed class CharacterSim
{
    /// <summary>Reserved item id of the basic snack (N10).</summary>
    public const string BasicSnack = "_basic";

    private const double MsPerHour = 3_600_000d;
    private const string ActionTalk = "talk";
    private const string ActionSnack = "snack";
    private const string ActionPet = "pet";
    private const string ActionGift = "gift";
    private const string ActionCheer = "cheer";
    private const string StateIdle = "idle";

    private readonly GameData _data;
    private readonly SaveModel _save;
    private readonly Dictionary<string, string> _stateOf = new(StringComparer.Ordinal);

    /// <summary>Creates the simulation over save.characters and save.roster.</summary>
    public CharacterSim(GameData data, SaveModel save)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _save = save ?? throw new ArgumentNullException(nameof(save));
    }

    /// <summary>Raised when a character's affection stage rises: (charId, new stage number starting at 1).</summary>
    public event Action<string, int>? StageUp;

    /// <summary>
    /// Advances gauges by simMs for every non-orphan roster member. Mood source per character: any unit working = rise; else main
    /// unit asking/permission/humming = hold; else (bored, no assignment, off duty) = fall. Affection grows by
    /// rate x g x mood multiplier x hours. unitStates must carry CharId (Engine fills it). simMs &lt;= 0 changes nothing.
    /// </summary>
    public void SimTick(long simMs, IReadOnlyList<UnitStateView> unitStates, int comfort)
    {
        ArgumentNullException.ThrowIfNull(unitStates);
        _stateOf.Clear();
        foreach (UnitStateView unit in unitStates)
        {
            if (unit.CharId is not null && unit.Aid is null)
            {
                _stateOf[unit.CharId] = StateName(unit.State);
            }
        }

        if (simMs <= 0)
        {
            return;
        }

        double hours = simMs / MsPerHour;
        MoodConfig mood = _data.Mood;
        double cap = Math.Max(1, _data.Furniture.ComfortCap);
        double f = 1 + (mood.ComfortEffect * Math.Clamp(comfort, 0, cap) / cap);
        foreach (string charId in ActiveIds())
        {
            SaveCharacterState state = EnsureState(charId);
            List<UnitStateView> units = unitStates.Where(u => u.CharId == charId).ToList();
            UnitStateView? main = units.FirstOrDefault(u => u.Aid is null);
            double multiplier = MoodMultiplier(state.Mood);
            if (units.Any(u => u.State == UnitState.Working))
            {
                state.Mood = ClampMood(state.Mood + (mood.RisePerSimHour * f * hours));
            }
            else if (main is null || main.State is not (UnitState.Asking or UnitState.Permission or UnitState.Humming))
            {
                state.Mood = ClampMood(state.Mood - (mood.FallPerSimHour / f * hours));
            }

            double gain = _data.Affection.RatePerSimHour * GrowthRate(charId) * multiplier * hours;
            AddAffection(charId, gain);
        }
    }

    /// <summary>Talk: the refuse_at-th talk in a window and later ones refuse; a normal talk adds affection and resets g.</summary>
    public Reaction Talk(string charId, long now)
    {
        int count = Bump(charId, ActionTalk, now);
        if (count >= _data.Interactions.Talk.RefuseAt)
        {
            return MakeReaction(charId, ActionTalk, ReactionKind.Refuse);
        }

        ActionGain(charId, _data.Affection.Gains.Talk);
        return MakeReaction(charId, ActionTalk, ReactionKind.Normal);
    }

    /// <summary>
    /// Snack (basic "_basic" or an item fed directly): an exception pair always likes without counting; otherwise the
    /// full_at-th snack in a window and later ones are Full (no change). Accepted snacks add mood snack_gain and affection, reset g.
    /// The caller pays only when the reaction is Normal or Like.
    /// </summary>
    public Reaction Snack(string charId, long now, string itemId = BasicSnack)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ReactionKind kind = SnackReaction(charId, itemId, now);
        if (kind != ReactionKind.Full)
        {
            // Affection uses the mood band before this snack's mood gain.
            ActionGain(charId, _data.Affection.Gains.Snack);
            SaveCharacterState state = EnsureState(charId);
            state.Mood = ClampMood(state.Mood + _data.Mood.SnackGain);
        }

        return MakeReaction(charId, ActionSnack, kind);
    }

    /// <summary>
    /// Pet: from the special_at-th pet in a window the reaction is special — stage &gt;= pet_high_stage_min gives SpecialLike
    /// (pet gain plus the special bonus), otherwise SpecialRefuse with no affection or g change.
    /// </summary>
    public Reaction Pet(string charId, long now)
    {
        int count = Bump(charId, ActionPet, now);
        AffectionGains gains = _data.Affection.Gains;
        if (count >= _data.Interactions.Pet.SpecialAt)
        {
            if (StageOf(charId) >= _data.Affection.PetHighStageMin)
            {
                ActionGain(charId, gains.Pet + gains.PetSpecialBonus);
                return MakeReaction(charId, ActionPet, ReactionKind.SpecialLike);
            }

            return MakeReaction(charId, ActionPet, ReactionKind.SpecialRefuse);
        }

        ActionGain(charId, gains.Pet);
        return MakeReaction(charId, ActionPet, ReactionKind.Normal);
    }

    /// <summary>
    /// Gift of a snack item (thingId in items.json; counts into the snack streak, Full = no change and no limit use) or of a
    /// furniture (any other id). Accepted gifts are big (last_big_gift_ms missing or now - last &gt;= big_cooldown_h, which then
    /// becomes now) or small (time unchanged); snack gifts also add mood snack_gain. g resets on accepted gifts.
    /// </summary>
    public Reaction Gift(string charId, string thingId, long now)
    {
        ArgumentNullException.ThrowIfNull(thingId);
        bool isSnack = _data.Items.Items.Any(i => i.Id == thingId);
        ReactionKind kind = ReactionKind.Normal;
        if (isSnack)
        {
            kind = SnackReaction(charId, thingId, now);
            if (kind == ReactionKind.Full)
            {
                return MakeReaction(charId, ActionGift, kind);
            }
        }

        long cooldownMs = _data.Interactions.Gift.BigCooldownH * 3_600_000L;
        bool big = !_save.LastBigGiftMs.TryGetValue(charId, out long last)
                   || Clocks.Elapsed(now, Clocks.ClampFuture(last, now)) >= cooldownMs;
        AffectionGains gains = _data.Affection.Gains;
        if (big)
        {
            _save.LastBigGiftMs[charId] = now;
        }

        ActionGain(charId, big ? gains.GiftBig : gains.GiftSmall);
        if (isSnack)
        {
            SaveCharacterState state = EnsureState(charId);
            state.Mood = ClampMood(state.Mood + _data.Mood.SnackGain);
        }

        return MakeReaction(charId, ActionGift, kind);
    }

    /// <summary>Cheer on a working unit (the caller checks working): within cooldown_sec of the same unit instance id the
    /// reaction is Invalid with no change; otherwise affection rises, g resets and the cooldown restarts (R9).</summary>
    public Reaction Cheer(string unitInstanceId, string charId, long now)
    {
        ArgumentNullException.ThrowIfNull(unitInstanceId);
        long cooldownMs = _data.Interactions.Cheer.CooldownSec * 1_000L;
        if (_save.CheerCooldowns.TryGetValue(unitInstanceId, out long last)
            && Clocks.Elapsed(now, Clocks.ClampFuture(last, now)) < cooldownMs)
        {
            return MakeReaction(charId, ActionCheer, ReactionKind.Invalid);
        }

        _save.CheerCooldowns[unitInstanceId] = now;
        ActionGain(charId, _data.Affection.Gains.Cheer);
        return MakeReaction(charId, ActionCheer, ReactionKind.Normal);
    }

    /// <summary>Checks Rename without changing anything: roster member, then R7 DisplayNames.Validate (error key in TxResult).</summary>
    public TxResult CheckRename(string charId, string name) => ValidateRename(charId, name, out _, out _);

    /// <summary>Renames through R7 DisplayNames.Validate; the error key comes back in TxResult. No g reset, no streak.</summary>
    public TxResult Rename(string charId, string name)
    {
        TxResult check = ValidateRename(charId, name, out SaveRosterMember? member, out string? normalized);
        if (check.Ok)
        {
            member!.DisplayName = normalized;
        }

        return check;
    }

    private TxResult ValidateRename(string charId, string name, out SaveRosterMember? member, out string? normalized)
    {
        ArgumentNullException.ThrowIfNull(charId);
        normalized = null;
        member = _save.Roster.FirstOrDefault(m => m.CharId == charId);
        if (member is null)
        {
            return new TxResult(false, ReasonKeys.InvalidTarget, 0);
        }

        (normalized, string? errorKey) = DisplayNames.Validate(name, _data.Interactions.Rename.MaxLen);
        return normalized is null ? new TxResult(false, errorKey, 0) : new TxResult(true, null, 0);
    }

    /// <summary>Toggles a favorite in save.favorites (most recent first, same list instance the Assigner reads). No affection or g change.</summary>
    public void ToggleFavorite(string charId, long now)
    {
        ArgumentNullException.ThrowIfNull(charId);
        int removed = _save.Favorites.RemoveAll(f => f.CharId == charId);
        if (removed == 0)
        {
            _save.Favorites.Insert(0, new Favorite(charId, now));
        }
    }

    /// <summary>Adds one turn of xp: min(log2(1 + tokens), economy.xp_turn_cap). Returns the amount added.</summary>
    public double AddTurnXp(string charId, long tokens)
    {
        double xp = TurnXp(tokens, _data.Economy.XpTurnCap);
        SaveCharacterState state = EnsureState(charId);
        state.Xp += xp;
        return xp;
    }

    /// <summary>Turn xp formula min(log2(1 + x), cap) for x &gt;= 0 (cap = economy.xp_turn_cap).</summary>
    public static double TurnXp(long tokens, double cap) => Math.Min(Math.Log2(1d + Math.Max(0, tokens)), cap);

    /// <summary>Live off-duty bonus (C2: never during catch-up): mood += off_duty_bonus, clamped.</summary>
    public void OffDutyBonus(string charId)
    {
        SaveCharacterState state = EnsureState(charId);
        state.Mood = ClampMood(state.Mood + _data.Mood.OffDutyBonus);
    }

    /// <summary>R15: v &lt; low_max_exclusive = Low, v &gt;= high_min_inclusive = High, otherwise Mid (boundaries belong upward).</summary>
    public static MoodBand MoodBandOf(double v, MoodBands bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (v < bands.LowMaxExclusive)
        {
            return MoodBand.Low;
        }

        return v >= bands.HighMinInclusive ? MoodBand.High : MoodBand.Mid;
    }

    /// <summary>Growth rate g = clamp(1 - k ln(1 + t / tau), g_min, g_max), t = sim time since the last reset.</summary>
    public double GrowthRate(string charId)
    {
        SaveCharacterState state = EnsureState(charId);
        GrowthConfig growth = _data.Affection.Growth;
        double hours = Clocks.Elapsed(_save.SimClockMs, state.GResetSimMs) / MsPerHour;
        double tau = growth.TauSimHours > 0 ? growth.TauSimHours : 1;
        double g = 1 - (growth.K * Math.Log(1 + (hours / tau)));
        return Math.Clamp(g, growth.GMin, growth.GMax);
    }

    /// <summary>Affection stage number (1-based): count of stage thresholds &lt;= affection.</summary>
    public int StageOf(string charId)
    {
        return StageFor(EnsureState(charId).Affection);
    }

    /// <summary>Mood band of a character.</summary>
    public MoodBand MoodBandOfChar(string charId) => MoodBandOf(EnsureState(charId).Mood, _data.Mood.Bands);

    /// <summary>Returns the saved gauges of a character, creating them with the data initial values (g reset = current sim clock).</summary>
    public SaveCharacterState EnsureState(string charId)
    {
        ArgumentNullException.ThrowIfNull(charId);
        if (!_save.Characters.TryGetValue(charId, out SaveCharacterState? state))
        {
            state = new SaveCharacterState
            {
                Mood = _data.Mood.Initial,
                Affection = _data.Affection.Initial,
                GResetSimMs = _save.SimClockMs,
                Xp = 0,
            };
            _save.Characters[charId] = state;
        }

        return state;
    }

    /// <summary>Removes cheer cooldown entries older than cooldown_sec (R18 save cleanup); returns the removed count.</summary>
    public int PruneCheerCooldowns(long now)
    {
        long cooldownMs = _data.Interactions.Cheer.CooldownSec * 1_000L;
        List<string> stale = _save.CheerCooldowns.Where(p => Clocks.Elapsed(now, p.Value) > cooldownMs).Select(p => p.Key).ToList();
        foreach (string key in stale)
        {
            _save.CheerCooldowns.Remove(key);
        }

        return stale.Count;
    }

    private ReactionKind SnackReaction(string charId, string itemId, long now)
    {
        if (_data.Items.SnackExceptions.Any(e => e.CharId == charId && e.ItemId == itemId))
        {
            return ReactionKind.Like;
        }

        int count = Bump(charId, ActionSnack, now);
        return count >= _data.Interactions.Snack.FullAt ? ReactionKind.Full : ReactionKind.Normal;
    }

    // Streak window (F9): restart when now - window_start >= window or now < window_start (clock went back), then count += 1.
    private int Bump(string charId, string action, long now)
    {
        ArgumentNullException.ThrowIfNull(charId);
        if (!_save.Streaks.TryGetValue(charId, out Dictionary<string, StreakState>? actions))
        {
            actions = new Dictionary<string, StreakState>(StringComparer.Ordinal);
            _save.Streaks[charId] = actions;
        }

        long windowMs = _data.Interactions.WindowMin * 60_000L;
        actions.TryGetValue(action, out StreakState? streak);
        if (streak is null || now < streak.WindowStartMs || now - streak.WindowStartMs >= windowMs)
        {
            streak = new StreakState(now, 0);
        }

        streak = streak with { Count = streak.Count + 1 };
        actions[action] = streak;
        return streak.Count;
    }

    // Action gain: data value x mood multiplier (no g), then g resets to 1 (gain first, reset after).
    private void ActionGain(string charId, double baseGain)
    {
        SaveCharacterState state = EnsureState(charId);
        AddAffection(charId, baseGain * MoodMultiplier(state.Mood));
        state.GResetSimMs = _save.SimClockMs;
    }

    private void AddAffection(string charId, double amount)
    {
        if (amount <= 0)
        {
            return;
        }

        SaveCharacterState state = EnsureState(charId);
        int before = StageFor(state.Affection);
        state.Affection = Math.Min(_data.Affection.Max, state.Affection + amount);
        int after = StageFor(state.Affection);
        if (after > before)
        {
            StageUp?.Invoke(charId, after);
        }
    }

    private int StageFor(double affection)
    {
        int stage = 0;
        foreach (double threshold in _data.Affection.StageThresholds)
        {
            if (affection >= threshold)
            {
                stage++;
            }
        }

        return Math.Max(1, stage);
    }

    private double MoodMultiplier(double mood)
    {
        MoodMultipliers m = _data.Mood.AffectionMultiplier;
        return MoodBandOf(mood, _data.Mood.Bands) switch
        {
            MoodBand.Low => m.Low,
            MoodBand.High => m.High,
            _ => m.Mid,
        };
    }

    private double ClampMood(double v)
    {
        IReadOnlyList<double> range = _data.Mood.Range;
        double min = range.Count > 0 ? range[0] : 0;
        double max = range.Count > 1 ? range[1] : 100;
        return Math.Clamp(v, min, max);
    }

    private IEnumerable<string> ActiveIds()
    {
        var pool = new HashSet<string>(_data.Characters.Characters.Select(c => c.Id), StringComparer.Ordinal);
        return _save.Roster.Select(m => m.CharId).Where(pool.Contains).ToList();
    }

    // Dialogue pick (F9): candidates match (action, reaction) and every non-null condition (stage range, mood band, state).
    // Among them the most specific tier wins (state > stage > mood > none), then data order. Deterministic, no randomness.
    private Reaction MakeReaction(string charId, string action, ReactionKind kind)
    {
        string reaction = ReactionName(kind);
        int stage = StageOf(charId);
        string band = BandName(MoodBandOfChar(charId));
        string state = _stateOf.TryGetValue(charId, out string? s) ? s : StateIdle;
        IReadOnlyList<DialogueLine> lines = DialogueSet(charId);
        DialogueLine? best = null;
        int bestTier = -1;
        foreach (DialogueLine line in lines)
        {
            if (line.Action != action || line.Reaction != reaction
                || (line.MinStage is int min && stage < min) || (line.MaxStage is int max && stage > max)
                || (line.MoodBand is not null && line.MoodBand != band) || (line.State is not null && line.State != state))
            {
                continue;
            }

            int tier = line.State is not null ? 3 : (line.MinStage is not null || line.MaxStage is not null) ? 2 : line.MoodBand is not null ? 1 : 0;
            if (tier > bestTier)
            {
                best = line;
                bestTier = tier;
            }
        }

        string lineKey = best?.LineKey ?? "dialogue." + action + "." + reaction;
        return new Reaction(kind, lineKey, PoseFor(reaction));
    }

    private IReadOnlyList<DialogueLine> DialogueSet(string charId)
    {
        CharacterDef? def = _data.Characters.Characters.FirstOrDefault(c => c.Id == charId);
        string setId = def?.DialogueSet ?? "default";
        if (_data.Dialogue.Sets.TryGetValue(setId, out IReadOnlyList<DialogueLine>? lines))
        {
            return lines;
        }

        return _data.Dialogue.Sets.TryGetValue("default", out IReadOnlyList<DialogueLine>? fallback) ? fallback : Array.Empty<DialogueLine>();
    }

    // poses.json reactions[reaction]; a missing entry falls back to the "react" required key (or the first required key).
    private string PoseFor(string reaction)
    {
        PosesConfig poses = _data.Poses;
        if (poses.Reactions.TryGetValue(reaction, out string? pose))
        {
            return pose;
        }

        return poses.Required.Contains("react") ? "react" : poses.Required.FirstOrDefault() ?? "react";
    }

    private static string ReactionName(ReactionKind kind) => kind switch
    {
        ReactionKind.Normal => "normal",
        ReactionKind.Like => "like",
        ReactionKind.Refuse => "refuse",
        ReactionKind.Full => "full",
        ReactionKind.SpecialLike => "special_like",
        ReactionKind.SpecialRefuse => "special_refuse",
        _ => "invalid",
    };

    private static string BandName(MoodBand band) => band switch
    {
        MoodBand.Low => "low",
        MoodBand.High => "high",
        _ => "mid",
    };

    private static string StateName(UnitState state) => state switch
    {
        UnitState.Working => "working",
        UnitState.Asking => "asking",
        UnitState.Permission => "permission",
        UnitState.Humming => "humming",
        UnitState.Bored => "bored",
        _ => "off_duty",
    };
}
