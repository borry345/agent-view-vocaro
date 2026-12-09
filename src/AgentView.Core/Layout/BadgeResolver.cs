using System;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R40: status badge of a card and status dot of a subagent row. Single owner; the band and the desktop share it.</summary>
public static class BadgeResolver
{
    /// <summary>Badge key of the first badges.json rule whose conditions all match (a missing condition matches anything).</summary>
    public static string Resolve(CardBadgeInput input, BadgesConfig cfg)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(cfg);
        foreach (BadgeRule rule in cfg.Rules)
        {
            if (Matches(rule.When, input))
            {
                return rule.Icon;
            }
        }

        throw new InvalidOperationException("badges.json has no matching rule; the loader requires an unconditional last rule.");
    }

    /// <summary>Row dot: done rows show done, otherwise calling over error over working.</summary>
    public static RowDot Dot(UnitStateView unit, bool done)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (done)
        {
            return RowDot.Done;
        }

        if (unit.State is UnitState.Asking or UnitState.Permission)
        {
            return RowDot.Calling;
        }

        return unit.Error ? RowDot.Error : RowDot.Working;
    }

    private static bool Matches(BadgeWhen w, CardBadgeInput i) =>
        (w.Kind is null || w.Kind == (i.Kind == CardKind.Idle ? "idle" : "session"))
        && (w.State is null || (i.State is { } s && w.State == Bubbles.StateId(s)))
        && (w.Error is null || w.Error == i.Error)
        && (w.ExitCause is null || (i.ExitCause is { } c && w.ExitCause == (c == ExitCause.Unplugged ? "unplugged" : "normal")))
        && (w.SubagentWait is null || w.SubagentWait == i.SubagentWait)
        && (w.CompleteEffect is null || w.CompleteEffect == i.CompleteEffect);
}
