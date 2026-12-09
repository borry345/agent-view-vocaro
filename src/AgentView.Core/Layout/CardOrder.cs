using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>
/// R21: card order. Rank permission 0, asking 1, working 2, humming 3, bored 4, off duty 5, resting 6; then real characters
/// before null ones, the longer stay first, then the sid in ordinal order. Two resting cards compare equal, so a stable sort
/// keeps the roster join order.
/// </summary>
public sealed class CardOrder : IComparer<SessionCard>
{
    /// <summary>The only instance.</summary>
    public static readonly CardOrder Instance = new();

    private CardOrder()
    {
    }

    /// <summary>State rank of a card; a card without a state is a resting card.</summary>
    public static int Rank(SessionCard c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return c.State switch
        {
            UnitState.Permission => 0,
            UnitState.Asking => 1,
            UnitState.Working => 2,
            UnitState.Humming => 3,
            UnitState.Bored => 4,
            UnitState.OffDuty => 5,
            _ => 6,
        };
    }

    /// <inheritdoc />
    public int Compare(SessionCard? x, SessionCard? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        int rank = Rank(x).CompareTo(Rank(y));
        if (rank != 0 || Rank(x) == 6)
        {
            return rank;
        }

        int real = (x.CharId is null).CompareTo(y.CharId is null);
        if (real != 0)
        {
            return real;
        }

        int since = x.StateSinceMs.CompareTo(y.StateSinceMs);
        return since != 0 ? since : string.CompareOrdinal(x.Sid, y.Sid);
    }
}
