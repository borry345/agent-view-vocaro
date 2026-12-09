namespace AgentView.Core.Types;

/// <summary>Save economy section (currency is long, saturating; F3).</summary>
public sealed class SaveEconomy
{
    /// <summary>Currency balance.</summary>
    public long Balance { get; set; }

    /// <summary>Weighted tokens not yet converted.</summary>
    public long TokenRemainder { get; set; }
}
