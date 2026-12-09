namespace AgentView.Core.Types;

/// <summary>Save furniture instance (R18).</summary>
public sealed class SaveFurnitureItem
{
    /// <summary>Instance id.</summary>
    public string Iid { get; set; } = string.Empty;

    /// <summary>Furniture definition id.</summary>
    public string DefId { get; set; } = string.Empty;

    /// <summary>Placed slot or null when in storage.</summary>
    public SlotRef? Placed { get; set; }

    /// <summary>Owner character for gifted furniture.</summary>
    public string? OwnerChar { get; set; }

    /// <summary>True for first-run default furniture.</summary>
    public bool IsDefault { get; set; }
}
