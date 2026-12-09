namespace AgentView.Core.Types;

/// <summary>Save dorm section.</summary>
public sealed class SaveDorm
{
    /// <summary>Current dorm grade.</summary>
    public int Grade { get; set; } = 1;

    /// <summary>Upgrade in progress or null.</summary>
    public DormUpgrade? Upgrade { get; set; }
}
