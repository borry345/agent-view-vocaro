using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.Core.Contracts;

/// <summary>Hook event source used by catch-up and live polling (implemented by Ingest.EventReader).</summary>
public interface IEventSource
{
    /// <summary>Events from the first retained file up to (not including) until; does not move the cursor.</summary>
    IEnumerable<HookEvent> ReplayAll(EventCursor until);

    /// <summary>Reads from Cursor up to the last newline and advances Cursor.</summary>
    IReadOnlyList<HookEvent> Poll();

    /// <summary>Position consumed so far.</summary>
    EventCursor Cursor { get; }

    /// <summary>Deletes retained files strictly before savedCursor older than retentionDays; returns the deleted count.</summary>
    int Prune(long nowMs, int retentionDays, EventCursor savedCursor);
}
