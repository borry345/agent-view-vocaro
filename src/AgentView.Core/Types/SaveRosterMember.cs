namespace AgentView.Core.Types;

/// <summary>Save roster entry (R18).</summary>
public sealed class SaveRosterMember
{
    /// <summary>Character id.</summary>
    public string CharId { get; set; } = string.Empty;

    /// <summary>Join order, starting at 1.</summary>
    public int JoinSeq { get; set; }

    /// <summary>Join time in epoch ms.</summary>
    public long JoinedAt { get; set; }

    /// <summary>Skin slot of the character.</summary>
    public string SkinId { get; set; } = string.Empty;

    /// <summary>Renamed display name, or null for the default name.</summary>
    public string? DisplayName { get; set; }
}
