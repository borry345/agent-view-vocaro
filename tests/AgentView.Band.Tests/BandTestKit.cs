using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.Band.Tests;

internal static class BandTestKit
{
    public static readonly BandLayoutConfig Cfg = new(CardWidth: 150, CardHeight: 100, RowHeight: 20, HudRowHeight: 24,
                                                      AvatarSize: 70, BadgeSize: 24, OffDutyAlpha: 0.5, GaugeWidth: 3, GaugeColor: "#fff");

    public static SessionCard Card(string? sid, UnitState? state, long since = 0, string? charId = "mikku", bool isNull = false,
                                   int rows = 0, CardKind? kind = null) =>
        new(kind ?? (state is null ? CardKind.Idle : CardKind.Session), sid, isNull ? null : charId, isNull, state, since,
            "badge_working", sid ?? "idle", null, null, false, false, null, Rows(rows), new PortraitRef(charId, "default", isNull));

    public static IReadOnlyList<SubagentRow> Rows(int n)
    {
        var rows = new List<SubagentRow>();
        for (int i = 1; i <= n; i++)
        {
            rows.Add(new SubagentRow("a" + i, i, RowDot.Working, "row" + i, false));
        }

        return rows;
    }

    public static readonly BadgesConfig Badges = AgentView.Data.GameDataLoader.Load(string.Empty).Data.Badges;

    public static CardContext Ctx(BarScope scope = BarScope.SessionsOnly, LabelSource label = LabelSource.Title,
                                  IReadOnlySet<string>? tucked = null, bool onboarding = false, int issues = 0,
                                  IReadOnlyDictionary<string, long>? deadlines = null, double height = double.PositiveInfinity,
                                  IReadOnlySet<string>? expanded = null) =>
        new(scope, label, tucked ?? new HashSet<string>(), onboarding, issues, Badges, deadlines, height, expanded);

    public static UnitStateView MainUnit(string sid, UnitState state, long since = 1000, string? tool = null, bool error = false) =>
        new(sid, null, 1, state, since, null, since, null, error, tool);

    public static UnitStateView Sub(string sid, string aid, int n, UnitState state, long since = 1000, string? type = "Explore",
                                    string? tool = null, bool error = false) =>
        new(sid, aid, n, state, since, null, since, null, error, tool, type);

    public static SessionView Session(string sid, UnitState main, UnitState? shown = null, long since = 1000, string? cwd = null,
                                      string? title = null, bool wait = false, bool error = false, int? pid = null,
                                      IReadOnlyList<UnitStateView>? subs = null, IReadOnlyList<DoneSubagentView>? done = null)
    {
        var units = new List<UnitStateView> { MainUnit(sid, shown ?? main, since, error: error) };
        if (subs is not null)
        {
            units.AddRange(subs);
        }

        return new SessionView(sid, cwd, main, since, units, false, shown ?? main, pid, wait, error, title, done);
    }

    public static BandModel Model(IReadOnlyList<SessionView>? sessions = null, IReadOnlyList<Assignment>? assignments = null,
                                  IReadOnlyList<RosterEntry>? roster = null, IReadOnlyList<ClosedSessionView>? closed = null,
                                  IReadOnlyList<SessionEffect>? effects = null, IReadOnlyList<string>? onLeave = null,
                                  long balance = 0) =>
        new(balance, 1, 0, roster ?? new List<RosterEntry>(), sessions ?? new List<SessionView>(), assignments ?? new List<Assignment>(),
            new List<string>(), "favorite_affection", null, null, RecentlyClosed: closed, Effects: effects, OnLeave: onLeave);

    public static Assignment Assign(string sid, string? charId) => new(sid, charId, 0, 1, null);

    public static RosterEntry Rost(string charId, int seq = 1, string skin = "default", bool orphan = false, string? name = null) =>
        new(charId, seq, 0, skin, name, orphan);
}
