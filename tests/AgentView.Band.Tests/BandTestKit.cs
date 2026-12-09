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
}
