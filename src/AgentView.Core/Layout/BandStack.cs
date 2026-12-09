using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R55: stacks cards top to bottom and decides how many fit; the rest becomes the "+N" chip.</summary>
public static class BandStack
{
    /// <summary>
    /// Arranges the ordered cards. Whole cards only; an expanded card is followed by its tree rows. When something does not fit,
    /// the "+N" row is one more HUD row and the fit is repeated (at most twice).
    /// </summary>
    public static BandStackResult Arrange(IReadOnlyList<SessionCard> ordered, IReadOnlySet<string> expandedSids,
                                          int hudRowsWithoutOverflow, double availableHeight, BandLayoutConfig cfg)
    {
        ArgumentNullException.ThrowIfNull(ordered);
        ArgumentNullException.ThrowIfNull(expandedSids);
        ArgumentNullException.ThrowIfNull(cfg);

        int hudRows = hudRowsWithoutOverflow;
        int visible = Fit(ordered, expandedSids, availableHeight - (hudRows * cfg.HudRowHeight), cfg);
        if (visible < ordered.Count)
        {
            hudRows++;
            visible = Fit(ordered, expandedSids, availableHeight - (hudRows * cfg.HudRowHeight), cfg);
        }

        var cardTops = new List<double>(visible);
        var rowTops = new List<double>();
        double y = 0;
        for (int i = 0; i < visible; i++)
        {
            cardTops.Add(y);
            y += cfg.CardHeight;
            if (IsExpanded(ordered[i], expandedSids))
            {
                foreach (SubagentRow unused in ordered[i].Rows)
                {
                    rowTops.Add(y);
                    y += cfg.RowHeight;
                }
            }
        }

        return new BandStackResult(visible, cardTops, rowTops, y, hudRows, y + (hudRows * cfg.HudRowHeight));
    }

    private static int Fit(IReadOnlyList<SessionCard> ordered, IReadOnlySet<string> expandedSids, double room, BandLayoutConfig cfg)
    {
        double used = 0;
        int n = 0;
        foreach (SessionCard c in ordered)
        {
            double h = cfg.CardHeight + (IsExpanded(c, expandedSids) ? c.Rows.Count * cfg.RowHeight : 0);
            if (used + h > room)
            {
                break;
            }

            used += h;
            n++;
        }

        return n;
    }

    private static bool IsExpanded(SessionCard c, IReadOnlySet<string> expandedSids) =>
        c.Sid is not null && c.Rows.Count > 0 && expandedSids.Contains(c.Sid);
}
