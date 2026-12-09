using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>R42: the agent is the nearest ancestor that two consecutive events of a session share (id and creation time).</summary>
public static class AgentPidSelector
{
    /// <summary>Entries farther than hostPid are never candidates; null when nothing qualifies.</summary>
    public static AncestorRef? Select(IReadOnlyList<AncestorRef> previous, IReadOnlyList<AncestorRef> current, int? hostPid)
    {
        foreach (AncestorRef item in current)
        {
            if (item.CtMs is not null && previous.Contains(item))
            {
                return item;
            }

            if (item.Pid == hostPid)
            {
                break;
            }
        }

        return null;
    }
}
