using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>
/// F13: builds the cards of the summary bar from the model in one pass — members (R37), card state, calling target (R47),
/// gauge deadline (R50), order (R21), tuck (R38), badge (R40), label (R41), tree rows (R39), stacking/overflow (R55) and HUD.
/// </summary>
public static class SessionCards
{
    private const string CompleteKind = "complete";

    /// <summary>Builds the band cards. Pure: the same inputs give the same cards.</summary>
    public static BandCards Build(BandModel model, long nowMs, BandLayoutConfig cfg, CardContext ctx)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(cfg);
        ArgumentNullException.ThrowIfNull(ctx);

        Func<string, string> text = ctx.Text ?? (k => k);
        Dictionary<string, Assignment> assignments = model.Assignments.ToDictionary(a => a.Sid, StringComparer.Ordinal);
        Dictionary<string, RosterEntry> roster = model.Roster.ToDictionary(r => r.CharId, StringComparer.Ordinal);
        HashSet<string> onLeave = new(model.OnLeave ?? Array.Empty<string>(), StringComparer.Ordinal);
        Dictionary<string, string> names = (model.Characters ?? Array.Empty<CharacterView>())
            .ToDictionary(c => c.CharId, c => c.DisplayName, StringComparer.Ordinal);

        var cards = new List<SessionCard>();
        var charsWithCard = new HashSet<string>(StringComparer.Ordinal);
        var openSids = new HashSet<string>(StringComparer.Ordinal);

        foreach (SessionView sv in model.Sessions.Where(s => s.MainState != UnitState.OffDuty).OrderBy(s => s.Sid, StringComparer.Ordinal))
        {
            openSids.Add(sv.Sid);
            assignments.TryGetValue(sv.Sid, out Assignment? assignment);
            SessionCard card = SessionCardOf(sv, assignment?.CharId, roster, model, nowMs, ctx, text);
            if (card.CharId is { } c)
            {
                charsWithCard.Add(c);
            }

            cards.Add(card);
        }

        foreach (ClosedSessionView closed in (model.RecentlyClosed ?? Array.Empty<ClosedSessionView>()).Where(c => !openSids.Contains(c.Sid)))
        {
            cards.Add(ClosedCardOf(closed, roster, ctx));
            if (closed.CharId is { } c)
            {
                charsWithCard.Add(c);
            }
        }

        bool onboardingShown = false;
        foreach (RosterEntry r in model.Roster.OrderBy(r => r.JoinSeq))
        {
            bool eligible = !r.IsOrphan && !onLeave.Contains(r.CharId) && !charsWithCard.Contains(r.CharId);
            bool everyone = ctx.Scope == BarScope.Everyone;
            bool onboarding = ctx.OnboardingCard && !onboardingShown && r.CharId == FirstRosterChar(model);
            if (eligible && (everyone || onboarding))
            {
                cards.Add(IdleCardOf(r, names, ctx));
                onboardingShown |= onboarding;
            }
        }

        List<SessionCard> members = cards.OrderBy(c => c, CardOrder.Instance).ToList();
        List<SessionCard> shown = members.Where(c => !ctx.TuckedKeys.Contains(KeyOf(c) ?? string.Empty)).ToList();
        int tucked = members.Count - shown.Count;
        int calling = members.Count(c => c.Calling);

        int hudRows = 3 + (ctx.UnresolvedIssues > 0 ? 1 : 0) + (tucked > 0 ? 1 : 0);
        BandStackResult stack = BandStack.Arrange(shown, ctx.ExpandedSids ?? new HashSet<string>(), hudRows, ctx.AvailableHeight, cfg);
        List<SessionCard> hidden = shown.Skip(stack.VisibleCount).ToList();
        var states = new List<KeyValuePair<string, int>>();
        foreach (IGrouping<string, SessionCard> g in hidden.GroupBy(StateIdOf).OrderBy(g => RankOfId(g.Key)))
        {
            states.Add(new KeyValuePair<string, int>(g.Key, g.Count()));
        }

        return new BandCards(shown.Take(stack.VisibleCount).ToList(), hidden.Count,
                             new HudModel(model.Balance, calling, ctx.UnresolvedIssues, tucked, ctx.Locked), states, members, stack);
    }

    private static string? KeyOf(SessionCard c) => c.IsNull ? c.Sid : c.CharId;

    private static string? FirstRosterChar(BandModel model) =>
        model.Roster.Where(r => !r.IsOrphan).OrderBy(r => r.JoinSeq).Select(r => r.CharId).FirstOrDefault();

    private static string StateIdOf(SessionCard c) => c.State is { } s ? Bubbles.StateId(s) : "idle";

    private static int RankOfId(string id) =>
        id == "idle" ? 6 : CardOrder.Rank(new SessionCard(CardKind.Session, null, null, false, StateFromId(id), 0, string.Empty, string.Empty,
                                                          null, null, false, false, null, Array.Empty<SubagentRow>(), new PortraitRef(null, string.Empty, false)));

    private static UnitState StateFromId(string id) => Enum.GetValues<UnitState>().First(s => Bubbles.StateId(s) == id);

    private static PortraitRef PortraitOf(string? charId, IReadOnlyDictionary<string, RosterEntry> roster) =>
        charId is null
            ? new PortraitRef(null, "default", true)
            : new PortraitRef(charId, roster.TryGetValue(charId, out RosterEntry? r) ? r.SkinId : "default", false);

    private static SessionCard IdleCardOf(RosterEntry r, IReadOnlyDictionary<string, string> names, CardContext ctx) =>
        new(CardKind.Idle, null, r.CharId, false, null, 0,
            BadgeResolver.Resolve(new CardBadgeInput(CardKind.Idle, null, false, null, false, false), ctx.Badges),
            LabelResolver.Label(CardKind.Idle, null, null, null, r.DisplayName ?? (names.TryGetValue(r.CharId, out string? n) ? n : r.CharId), ctx.Label),
            null, null, false, false, null, Array.Empty<SubagentRow>(), new PortraitRef(r.CharId, r.SkinId, false));

    private static SessionCard ClosedCardOf(ClosedSessionView closed, IReadOnlyDictionary<string, RosterEntry> roster, CardContext ctx)
    {
        string? folder = string.IsNullOrEmpty(closed.Cwd) ? null : FolderKeys.FolderLabel(closed.Cwd);
        return new SessionCard(CardKind.Session, closed.Sid, closed.CharId, closed.CharId is null, UnitState.OffDuty, closed.ClosedAtMs,
            BadgeResolver.Resolve(new CardBadgeInput(CardKind.Session, UnitState.OffDuty, false, closed.ExitCause, false, false), ctx.Badges),
            LabelResolver.Label(CardKind.Session, closed.Sid, null, folder, null, ctx.Label), folder, null, false, true, null,
            Array.Empty<SubagentRow>(), PortraitOf(closed.CharId, roster));
    }

    private static SessionCard SessionCardOf(SessionView sv, string? charId, IReadOnlyDictionary<string, RosterEntry> roster,
                                             BandModel model, long nowMs, CardContext ctx, Func<string, string> text)
    {
        UnitStateView? main = sv.Units.FirstOrDefault(u => u.Aid is null);
        IEnumerable<UnitStateView> subs = sv.Units.Where(u => u.Aid is not null).OrderBy(u => u.UnitNumber);
        UnitStateView? permission = subs.Where(u => u.State == UnitState.Permission).OrderBy(u => u.StateSinceTs).FirstOrDefault();

        UnitState state;
        long since = main?.StateSinceTs ?? sv.LastEventTs;
        if (permission is not null)
        {
            state = UnitState.Permission;
            since = permission.StateSinceTs;
        }
        else if (sv.MainState == UnitState.Asking)
        {
            state = UnitState.Asking;
        }
        else
        {
            state = sv.DisplayState ?? sv.MainState;
        }

        bool calling = state is UnitState.Asking or UnitState.Permission;
        UnitStateView? target = calling ? CallTarget(sv.Units) : null;
        string? callAid = target?.Aid;
        long? deadline = null;
        if (calling && ctx.DecisionDeadlines is { } deadlines
            && deadlines.TryGetValue(sv.Sid + "|" + (callAid ?? string.Empty), out long d) && d > nowMs)
        {
            deadline = d;
        }

        SessionEffect? fx = (model.Effects ?? Array.Empty<SessionEffect>())
            .FirstOrDefault(e => e.Sid == sv.Sid && e.Effect.Kind == CompleteKind && nowMs < e.Effect.UntilMs
                                 && e.Effect.BaseStateSinceMs == since);
        string? folder = string.IsNullOrEmpty(sv.Cwd) ? null : FolderKeys.FolderLabel(sv.Cwd);
        string badge = BadgeResolver.Resolve(new CardBadgeInput(CardKind.Session, state, sv.Error, null, sv.SubagentWait, fx is not null), ctx.Badges);

        return new SessionCard(CardKind.Session, sv.Sid, charId, charId is null, state, since, badge,
            LabelResolver.Label(CardKind.Session, sv.Sid, sv.SessionTitle, folder, null, ctx.Label), folder, sv.HostPid, calling, false,
            fx?.Effect, RowsOf(sv, text), PortraitOf(charId, roster), deadline, callAid, target?.StateSinceTs);
    }

    private static UnitStateView? CallTarget(IReadOnlyList<UnitStateView> units)
    {
        UnitStateView? best = units
            .Where(u => u.State is UnitState.Asking or UnitState.Permission)
            .OrderBy(u => u.StateSinceTs).ThenBy(u => u.Aid is null ? 0 : 1).ThenBy(u => u.UnitNumber)
            .FirstOrDefault();
        return best;
    }

    private static IReadOnlyList<SubagentRow> RowsOf(SessionView sv, Func<string, string> text)
    {
        var rows = new List<SubagentRow>();
        foreach (UnitStateView u in sv.Units.Where(u => u.Aid is not null).OrderBy(u => u.UnitNumber))
        {
            bool calling = u.State is UnitState.Asking or UnitState.Permission;
            rows.Add(new SubagentRow(u.Aid!, u.UnitNumber, BadgeResolver.Dot(u, false), RowLabel(u.AgentType, u.CurrentTool, u.UnitNumber, text), calling));
        }

        foreach (DoneSubagentView d in sv.DoneSubagents ?? Array.Empty<DoneSubagentView>())
        {
            rows.Add(new SubagentRow(d.Aid, d.UnitNumber, RowDot.Done, RowLabel(d.AgentType, null, d.UnitNumber, text), false));
        }

        return rows;
    }

    private static string RowLabel(string? type, string? tool, int number, Func<string, string> text)
    {
        if (string.IsNullOrEmpty(type))
        {
            return Fill(text("ui.card.row.unknown"), "하위 {n}", ("n", number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return string.IsNullOrEmpty(tool)
            ? type
            : Fill(text("ui.card.row.with_tool"), "{type} · {tool}", ("type", type), ("tool", tool));
    }

    private static string Fill(string template, string fallback, params (string Name, string Value)[] tokens)
    {
        string s = template.StartsWith("ui.", StringComparison.Ordinal) ? fallback : template;
        foreach ((string name, string value) in tokens)
        {
            s = s.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return s;
    }
}
