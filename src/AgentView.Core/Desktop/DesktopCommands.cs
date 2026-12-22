using System;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Game;
using AgentView.Core.Types;

namespace AgentView.Core.Desktop;

/// <summary>F23: commands a desktop character's menu sends that need more than the character id.</summary>
public static class DesktopCommands
{
    /// <summary>Cheer for the main unit of a session (F9), or null when the session has no assignment.</summary>
    public static Command? Cheer(BandModel model, string sid)
    {
        ArgumentNullException.ThrowIfNull(model);
        Assignment? assignment = model.Assignments.FirstOrDefault(a => a.Sid == sid);
        return assignment is null ? null : new Command(CommandKinds.Cheer, TargetId: UnitIds.MainInstanceId(sid, assignment.AssignSeq));
    }
}
