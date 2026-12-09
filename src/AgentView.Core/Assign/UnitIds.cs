using System;
using System.Globalization;

namespace AgentView.Core.Assign;

/// <summary>R9 unit instance ids. Cheer cooldowns attach to these ids, so a new assign_seq gives the main unit a new id.</summary>
public static class UnitIds
{
    /// <summary>Main unit id "{sid}#m{assignSeq}".</summary>
    public static string MainInstanceId(string sid, int assignSeq)
    {
        ArgumentNullException.ThrowIfNull(sid);
        return sid + "#m" + assignSeq.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Sub-agent unit id "{sid}#a{agentId}".</summary>
    public static string SubInstanceId(string sid, string agentId)
    {
        ArgumentNullException.ThrowIfNull(sid);
        ArgumentNullException.ThrowIfNull(agentId);
        return sid + "#a" + agentId;
    }
}
