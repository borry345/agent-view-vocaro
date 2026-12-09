namespace AgentView.Core.Types;

/// <summary>Save per-character gauges (R18).</summary>
public sealed class SaveCharacterState
{
    /// <summary>Boredom gauge 0..100.</summary>
    public double Mood { get; set; }

    /// <summary>Affection value.</summary>
    public double Affection { get; set; }

    /// <summary>Simulation clock value at the last growth reset.</summary>
    public long GResetSimMs { get; set; }

    /// <summary>Accumulated undistributed experience.</summary>
    public double Xp { get; set; }
}
