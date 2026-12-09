using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R57: the peek alert shown while the band is stowed and someone is calling. Pure; the App keeps the period start.</summary>
public static class PeekModel
{
    /// <summary>Builds the alert, or null when it must not show (not stowed, hidden, or nobody is calling).</summary>
    public static PeekView? Build(IReadOnlyList<SessionCard> members, PeekClock clock, long nowMs, PeekConfig cfg)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(cfg);
        if (!clock.Stowed || clock.BandHidden)
        {
            return null;
        }

        List<SessionCard> calling = members.Where(c => c.Kind == CardKind.Session && c.Calling).ToList();
        if (calling.Count == 0)
        {
            return null;
        }

        SessionCard target = calling
            .OrderBy(c => c.CallSinceMs ?? long.MaxValue)
            .ThenBy(c => c, CardOrder.Instance)
            .First();

        long period = cfg.PeriodSec * 1000L;
        long show = cfg.ShowSec * 1000L;
        long t0 = clock.T0Ms ?? nowMs;
        long into = Math.Max(0, nowMs - t0) % period;
        long periodStart = t0 + Math.Max(0, nowMs - t0) / period * period;
        bool inShowWindow = into < show;
        long next = inShowWindow ? periodStart + show : periodStart + period;
        bool shown = clock.ResponseOpen || (inShowWindow && !clock.FullscreenFront);

        return new PeekView(target.Sid ?? string.Empty, target.Portrait,
                            target.State == UnitState.Permission ? "permission" : "ask", target.Label, target.CallAid,
                            calling.Count - 1, shown, next);
    }
}
