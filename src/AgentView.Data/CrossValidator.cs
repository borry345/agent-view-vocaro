using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Data;

/// <summary>R13 cross-file data validation. Paths are JSON pointers inside FileName; PeerFileName is the conflicting file.</summary>
public static class CrossValidator
{
    /// <summary>Reserved id of the implicit basic snack; items.json must not contain it (N10).</summary>
    public const string BasicSnackId = "_basic";

    /// <summary>Lower bound of the three detection polls in seconds (SPEC F17).</summary>
    public const int DetectionPollMinSec = 2;

    /// <summary>Upper bound of the three detection polls in seconds (SPEC F17).</summary>
    public const int DetectionPollMaxSec = 5;

    private static readonly string[] RequiredStringKeys =
    {
        "state.working", "state.asking", "state.permission", "state.humming", "state.bored", "state.off_duty",
        "currency.name", "currency.format", "onboarding.line1", "onboarding.line2", "onboarding.line3", "null.name",
    };

    /// <summary>Returns every cross-validation issue in a deterministic order (empty when the data set is consistent).</summary>
    public static IReadOnlyList<DataIssue> Validate(GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var issues = new List<DataIssue>();
        CheckTiming(data.Timing, issues);
        CheckAffection(data.Affection, issues);
        CheckMood(data.Mood, issues);
        CheckEconomy(data.Economy, issues);
        CheckDorm(data.Dorm, issues);
        CheckCharacters(data, issues);
        CheckItems(data, issues);
        CheckFurniture(data, issues);
        CheckPoses(data.Poses, issues);
        CheckUi(data.Ui, issues);
        CheckChatter(data, issues);
        CheckDialogue(data, issues);
        CheckBadges(data.Badges, issues);
        CheckBehaviors(data, issues);
        CheckStringKeys(data, issues);
        return issues;
    }

    private static void CheckTiming(TimingConfig t, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Timing;
        if (t.HummingMin >= t.OffDutyThresholdMin)
        {
            issues.Add(new DataIssue(Owner, "/humming_min", null));
        }

        if ((long)t.OffDutyThresholdMin >= (long)t.Ingest.EventRetentionDays * 24 * 60)
        {
            issues.Add(new DataIssue(Owner, "/off_duty_threshold_min", null));
        }

        if (t.Ingest.DedupeWindowDays < 1)
        {
            issues.Add(new DataIssue(Owner, "/ingest/dedupe_window_days", null));
        }

        CheckPoll(t.Poll.EventsSec, "/poll/events_sec", issues);
        CheckPoll(t.Poll.TranscriptsSec, "/poll/transcripts_sec", issues);
        CheckPoll(t.Poll.DirMtimeSec, "/poll/dir_mtime_sec", issues);

        if (t.Save.MaxDelaySec < t.Save.DebounceSec)
        {
            issues.Add(new DataIssue(Owner, "/save/max_delay_sec", null));
        }

        if (t.HandshakeWaitSec <= t.Poll.EventsSec)
        {
            issues.Add(new DataIssue(Owner, "/handshake_wait_sec", null));
        }

        if (t.ActivityMatchSec <= t.Poll.EventsSec)
        {
            issues.Add(new DataIssue(Owner, "/activity_match_sec", null));
        }

        if (t.PeekShowSec >= t.PeekPeriodSec)
        {
            issues.Add(new DataIssue(Owner, "/peek_show_sec", null));
        }
    }

    private static void CheckPoll(int seconds, string path, List<DataIssue> issues)
    {
        if (seconds < DetectionPollMinSec || seconds > DetectionPollMaxSec)
        {
            issues.Add(new DataIssue(DataFiles.Timing, path, null));
        }
    }

    private static void CheckAffection(AffectionConfig a, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Affection;
        IReadOnlyList<double> th = a.StageThresholds;
        if (th.Count == 0 || th[0] != 0)
        {
            issues.Add(new DataIssue(Owner, "/stage_thresholds/0", null));
        }

        for (int i = 1; i < th.Count; i++)
        {
            if (th[i] <= th[i - 1])
            {
                issues.Add(new DataIssue(Owner, "/stage_thresholds/" + Num(i), null));
            }
        }

        if (th.Count > 0 && a.Max <= th[th.Count - 1])
        {
            issues.Add(new DataIssue(Owner, "/max", null));
        }

        if (a.PetHighStageMin < 1 || a.PetHighStageMin > th.Count)
        {
            issues.Add(new DataIssue(Owner, "/pet_high_stage_min", null));
        }

        if (a.Initial > a.Max)
        {
            issues.Add(new DataIssue(Owner, "/initial", null));
        }

        if (a.Growth.GMin > a.Growth.GMax)
        {
            issues.Add(new DataIssue(Owner, "/growth/g_min", null));
        }
    }

    private static void CheckMood(MoodConfig m, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Mood;
        if (m.Range.Count != 2 || m.Range[0] >= m.Range[1])
        {
            issues.Add(new DataIssue(Owner, "/range", null));
            return;
        }

        double lo = m.Range[0];
        double hi = m.Range[1];
        if (m.Bands.LowMaxExclusive > m.Bands.HighMinInclusive || m.Bands.LowMaxExclusive < lo || m.Bands.HighMinInclusive > hi)
        {
            issues.Add(new DataIssue(Owner, "/bands", null));
        }

        if (m.Initial < lo || m.Initial > hi)
        {
            issues.Add(new DataIssue(Owner, "/initial", null));
        }
    }

    private static void CheckEconomy(EconomyConfig e, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Economy;
        IReadOnlyList<CostBand> bands = e.Recruit.CostBands;
        for (int i = 0; i < bands.Count; i++)
        {
            if (bands[i].MinN > bands[i].MaxN || (i > 0 && bands[i].MinN != bands[i - 1].MaxN + 1))
            {
                issues.Add(new DataIssue(Owner, "/recruit/cost_bands/" + Num(i), null));
            }
        }
    }

    private static void CheckDorm(DormConfig d, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Dorm;
        IReadOnlyList<DormGrade> g = d.Grades;
        for (int i = 0; i < g.Count; i++)
        {
            string at = "/grades/" + Num(i);
            if (g[i].Grade != i + 1)
            {
                issues.Add(new DataIssue(Owner, at + "/grade", null));
            }

            if (i == 0 && g[i].CharCap < 2)
            {
                issues.Add(new DataIssue(Owner, at + "/char_cap", null));
            }

            if (i > 0 && g[i].CharCap < g[i - 1].CharCap)
            {
                issues.Add(new DataIssue(Owner, at + "/char_cap", null));
            }

            if (i > 0 && (g[i].UpgradeCost is null || g[i].UpgradeDurationMin is null))
            {
                issues.Add(new DataIssue(Owner, at + "/upgrade_cost", null));
            }
        }
    }

    private static void CheckCharacters(GameData data, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Characters;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<CharacterDef> chars = data.Characters.Characters;
        for (int i = 0; i < chars.Count; i++)
        {
            CharacterDef c = chars[i];
            string at = "/characters/" + Num(i);
            if (!seen.Add(c.Id))
            {
                issues.Add(new DataIssue(Owner, at + "/id", null));
            }

            if (!c.Skins.Any(s => s.Id == c.DefaultSkin))
            {
                issues.Add(new DataIssue(Owner, at + "/default_skin", null));
            }

            if (c.Skins.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != c.Skins.Count)
            {
                issues.Add(new DataIssue(Owner, at + "/skins", null));
            }

            CreditGroup? group = data.Credits.Groups.FirstOrDefault(g => g.Id == c.CreditGroup);
            if (group is null || !group.Characters.Contains(c.Id, StringComparer.Ordinal))
            {
                issues.Add(new DataIssue(Owner, at + "/credit_group", DataFiles.Credits));
            }

            if (!data.Dialogue.Sets.ContainsKey(c.DialogueSet))
            {
                issues.Add(new DataIssue(Owner, at + "/dialogue_set", DataFiles.Dialogue));
            }
        }
    }

    private static void CheckItems(GameData data, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Items;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<ItemDef> items = data.Items.Items;
        for (int i = 0; i < items.Count; i++)
        {
            string at = "/items/" + Num(i) + "/id";
            if (items[i].Id == BasicSnackId || !ids.Add(items[i].Id))
            {
                issues.Add(new DataIssue(Owner, at, null));
            }
        }

        var charIds = new HashSet<string>(data.Characters.Characters.Select(c => c.Id), StringComparer.Ordinal);
        IReadOnlyList<SnackException> ex = data.Items.SnackExceptions;
        for (int i = 0; i < ex.Count; i++)
        {
            string at = "/snack_exceptions/" + Num(i);
            if (ex[i].ItemId != BasicSnackId && !ids.Contains(ex[i].ItemId))
            {
                issues.Add(new DataIssue(Owner, at + "/item_id", null));
            }

            if (!charIds.Contains(ex[i].CharId))
            {
                issues.Add(new DataIssue(Owner, at + "/char_id", DataFiles.Characters));
            }
        }
    }

    private static void CheckFurniture(GameData data, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Furniture;
        var byId = new Dictionary<string, FurnitureDef>(StringComparer.Ordinal);
        var knownPoses = KnownPoses(data.Poses);
        IReadOnlyList<FurnitureDef> rows = data.Furniture.Furniture;
        for (int i = 0; i < rows.Count; i++)
        {
            string at = "/furniture/" + Num(i);
            if (!byId.TryAdd(rows[i].Id, rows[i]))
            {
                issues.Add(new DataIssue(Owner, at + "/id", null));
            }

            if (rows[i].Pose is not null && !knownPoses.Contains(rows[i].Pose!))
            {
                issues.Add(new DataIssue(Owner, at + "/pose", DataFiles.Poses));
            }
        }

        DormGrade? first = data.Dorm.Grades.Count > 0 ? data.Dorm.Grades[0] : null;
        var used = new HashSet<(string, int)>();
        IReadOnlyList<DefaultFurniture> defaults = data.Furniture.Defaults;
        for (int i = 0; i < defaults.Count; i++)
        {
            string at = "/defaults/" + Num(i);
            if (!byId.TryGetValue(defaults[i].DefId, out FurnitureDef? def))
            {
                issues.Add(new DataIssue(Owner, at + "/def_id", null));
                continue;
            }

            SlotRef slot = defaults[i].Placed;
            if (slot.SlotType != def.Slot || !used.Add((slot.SlotType, slot.Index)))
            {
                issues.Add(new DataIssue(Owner, at + "/placed", null));
            }

            int capacity = first is null ? 0 : (slot.SlotType == "wall" ? first.WallSlots : first.FloorSlots);
            if (slot.Index >= capacity)
            {
                issues.Add(new DataIssue(Owner, at + "/placed/index", DataFiles.Dorm));
            }
        }
    }

    private static void CheckPoses(PosesConfig p, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Poses;
        var required = new HashSet<string>(p.Required, StringComparer.Ordinal);
        foreach (string key in p.Fallback.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (required.Contains(key) || !FallsBackToRequired(key, p.Fallback, required))
            {
                issues.Add(new DataIssue(Owner, "/fallback/" + key, null));
            }
        }

        HashSet<string> known = KnownPoses(p);
        CheckPoseMap(p.States, "/states/", known, issues);
        CheckPoseMap(p.Actions, "/actions/", known, issues);
        CheckPoseMap(p.Reactions, "/reactions/", known, issues);
    }

    private static void CheckPoseMap(IReadOnlyDictionary<string, string> map, string prefix, HashSet<string> known, List<DataIssue> issues)
    {
        foreach (KeyValuePair<string, string> pair in map.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!known.Contains(pair.Value))
            {
                issues.Add(new DataIssue(DataFiles.Poses, prefix + pair.Key, null));
            }
        }
    }

    private static bool FallsBackToRequired(string start, IReadOnlyDictionary<string, string> fallback, HashSet<string> required)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        string current = start;
        while (!required.Contains(current))
        {
            if (!visited.Add(current) || !fallback.TryGetValue(current, out string? next))
            {
                return false;
            }

            current = next;
        }

        return true;
    }

    private static HashSet<string> KnownPoses(PosesConfig p)
    {
        var known = new HashSet<string>(p.Required, StringComparer.Ordinal);
        known.UnionWith(p.Fallback.Keys);
        return known;
    }

    private static void CheckUi(UiConfig ui, List<DataIssue> issues)
    {
        const string Owner = DataFiles.Ui;
        if (!ui.SortKeys.Any(s => s.Id == ui.DefaultSort))
        {
            issues.Add(new DataIssue(Owner, "/default_sort", null));
        }

        if (!ui.Scales.Contains(ui.DefaultScale))
        {
            issues.Add(new DataIssue(Owner, "/default_scale", null));
        }
    }

    private static void CheckBadges(BadgesConfig badges, List<DataIssue> issues)
    {
        if (!badges.Rules[badges.Rules.Count - 1].When.IsEmpty)
        {
            issues.Add(new DataIssue(DataFiles.Badges, "/rules/" + Num(badges.Rules.Count - 1) + "/when", null));
        }
    }

    private static void CheckChatter(GameData data, List<DataIssue> issues)
    {
        ChatterConfig c = data.Chatter;
        if (c.IntervalSec.Count != 2 || c.IntervalSec[0] > c.IntervalSec[1])
        {
            issues.Add(new DataIssue(DataFiles.Chatter, "/interval_sec", null));
        }

        for (int i = 0; i < c.Lines.Count; i++)
        {
            ChatterLine line = c.Lines[i];
            string at = "/lines/" + Num(i);
            IReadOnlyList<string> reply = line.Reply ?? Array.Empty<string>();
            CheckEmotes(data, new[] { line.Icon }, DataFiles.Chatter, _ => at + "/icon", issues);
            CheckEmotes(data, reply, DataFiles.Chatter, n => at + "/reply/" + Num(n), issues);

            // Nobody is there to answer a solo line; every other line is answered.
            if ((line.Kind == "solo") != (reply.Count == 0))
            {
                issues.Add(new DataIssue(DataFiles.Chatter, at + "/reply", null));
            }
        }
    }

    private static void CheckEmotes(GameData data, IReadOnlyList<string> names, string file, Func<int, string> path, List<DataIssue> issues)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (!data.Emotes.Emotes.ContainsKey(names[i]))
            {
                issues.Add(new DataIssue(file, path(i), DataFiles.Emotes));
            }
        }
    }

    private static void CheckBehaviors(GameData data, List<DataIssue> issues)
    {
        IReadOnlyList<DesktopBehavior> all = data.Behaviors.Behaviors;
        for (int i = 0; i < all.Count; i++)
        {
            DesktopBehavior b = all[i];
            string at = "/behaviors/" + Num(i);
            if (all.Take(i).Any(o => o.Id == b.Id))
            {
                issues.Add(new DataIssue(DataFiles.Behaviors, at + "/id", null));
            }

            if (b.Start.EverySec is { } every && every[0] > every[1])
            {
                issues.Add(new DataIssue(DataFiles.Behaviors, at + "/start/every_sec", null));
            }

            // A timer and a chatter line are for two; everything else is done by one.
            bool forTwo = b.Start.EverySec is not null || b.Start.On == "chatter";
            if (forTwo != (b.With is not null))
            {
                issues.Add(new DataIssue(DataFiles.Behaviors, at + "/with", null));
            }

            if (b.When is { Pose: not "stand" } when && !data.Desktop.Transitions.ContainsKey(when.Pose))
            {
                issues.Add(new DataIssue(DataFiles.Behaviors, at + "/when/pose", DataFiles.Desktop));
            }

            for (int s = 0; s < b.Steps.Count; s++)
            {
                BehaviorStep step = b.Steps[s];
                if (step.Sec is { } sec && sec[0] > sec[1])
                {
                    issues.Add(new DataIssue(DataFiles.Behaviors, at + "/steps/" + Num(s) + "/sec", null));
                }

                if (step.Times is { } times && times[0] > times[1])
                {
                    issues.Add(new DataIssue(DataFiles.Behaviors, at + "/steps/" + Num(s) + "/times", null));
                }

                // An idle behaviour has no other one, coming closer is only how a behaviour begins, and an event does not last.
                if ((b.Idle && step.Face) || (step.Approach is not null && (b.Idle || s > 0)) || (step.While && !b.Lasting))
                {
                    issues.Add(new DataIssue(DataFiles.Behaviors, at + "/steps/" + Num(s), null));
                }
            }
        }

        // There is always something to pick, in every posture.
        if (!all.Any(b => b.Idle && b.When is null))
        {
            issues.Add(new DataIssue(DataFiles.Behaviors, "/behaviors", null));
        }
    }

    private static void CheckDialogue(GameData data, List<DataIssue> issues)
    {
        foreach (KeyValuePair<string, IReadOnlyList<DialogueLine>> set in data.Dialogue.Sets.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            for (int i = 0; i < set.Value.Count; i++)
            {
                DialogueLine line = set.Value[i];
                string at = "/sets/" + set.Key + "/" + Num(i);
                CheckEmotes(data, line.Icons, DataFiles.Dialogue, n => at + "/icons/" + Num(n), issues);
                if (line.MinStage is not null && line.MaxStage is not null && line.MinStage > line.MaxStage)
                {
                    issues.Add(new DataIssue(DataFiles.Dialogue, at + "/min_stage", null));
                }
            }
        }
    }

    private static void CheckStringKeys(GameData data, List<DataIssue> issues)
    {
        IReadOnlyDictionary<string, string> strings = data.Strings.Strings;
        foreach (string key in RequiredStringKeys)
        {
            if (!strings.ContainsKey(key))
            {
                issues.Add(new DataIssue(DataFiles.Strings, "/strings/" + key, null));
            }
        }

        foreach ((string file, string path, string key) in ReferencedKeys(data))
        {
            if (!strings.ContainsKey(key))
            {
                issues.Add(new DataIssue(file, path, DataFiles.Strings));
            }
        }
    }

    private static IEnumerable<(string File, string Path, string Key)> ReferencedKeys(GameData data)
    {
        IReadOnlyList<CharacterDef> chars = data.Characters.Characters;
        for (int i = 0; i < chars.Count; i++)
        {
            yield return (DataFiles.Characters, "/characters/" + Num(i) + "/name_key", chars[i].NameKey);
            for (int s = 0; s < chars[i].Skins.Count; s++)
            {
                yield return (DataFiles.Characters, "/characters/" + Num(i) + "/skins/" + Num(s) + "/name_key", chars[i].Skins[s].NameKey);
            }
        }

        yield return (DataFiles.Characters, "/null_character/name_key", data.Characters.NullCharacter.NameKey);

        foreach (KeyValuePair<string, string> t in data.Chronicle.Templates.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            yield return (DataFiles.Chronicle, "/templates/" + t.Key, t.Value);
        }

        yield return (DataFiles.Chronicle, "/subtitle/more_key", data.Chronicle.Subtitle.MoreKey);

        for (int i = 0; i < data.Furniture.Furniture.Count; i++)
        {
            yield return (DataFiles.Furniture, "/furniture/" + Num(i) + "/name_key", data.Furniture.Furniture[i].NameKey);
        }

        for (int i = 0; i < data.Items.Items.Count; i++)
        {
            yield return (DataFiles.Items, "/items/" + Num(i) + "/name_key", data.Items.Items[i].NameKey);
        }

        for (int i = 0; i < data.Ui.SortKeys.Count; i++)
        {
            yield return (DataFiles.Ui, "/sort_keys/" + Num(i) + "/label_key", data.Ui.SortKeys[i].LabelKey);
        }
    }

    private static string Num(int i) => i.ToString(CultureInfo.InvariantCulture);
}
