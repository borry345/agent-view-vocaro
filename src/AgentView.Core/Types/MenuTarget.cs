namespace AgentView.Core.Types;

/// <summary>What the menu and the response window point at: a band card or a body in the dorm window or on the desktop.</summary>
public sealed record MenuTarget(CardKind Kind, string? Sid, string? CharId, bool IsNull, UnitState? State, bool Calling, bool OffDuty,
                                int? HostPid, string? FolderLabel, long StateSinceMs, string? CallAid = null)
{
    /// <summary>The target of a band card.</summary>
    public static MenuTarget From(SessionCard c)
    {
        System.ArgumentNullException.ThrowIfNull(c);
        return new MenuTarget(c.Kind, c.Sid, c.CharId, c.IsNull, c.State, c.Calling, c.State == UnitState.OffDuty, c.HostPid,
                              c.FolderLabel, c.StateSinceMs, c.CallAid);
    }
}
