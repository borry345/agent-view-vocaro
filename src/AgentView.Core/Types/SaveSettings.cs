namespace AgentView.Core.Types;

/// <summary>Save settings section.</summary>
public sealed class SaveSettings
{
    /// <summary>Selected band sort key.</summary>
    public string SortKey { get; set; } = "favorite_affection";

    /// <summary>Text overlay on/off.</summary>
    public bool Overlay { get; set; } = true;

    /// <summary>Integer art scale.</summary>
    public int Scale { get; set; } = 3;

    /// <summary>Saved band position or null for the default.</summary>
    public BandPosition? BandPos { get; set; }

    /// <summary>User-hidden band.</summary>
    public bool BandHidden { get; set; }

    /// <summary>Start with Windows.</summary>
    public bool Autostart { get; set; }
}
