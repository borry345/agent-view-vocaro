namespace AgentView.Core.Types;

/// <summary>Display copy of the hook install state (source of truth is install_state.json).</summary>
public sealed class SaveHookInfo
{
    /// <summary>Hooks installed.</summary>
    public bool Installed { get; set; }

    /// <summary>Install time in epoch ms.</summary>
    public long InstalledAtMs { get; set; }

    /// <summary>Last self test result.</summary>
    public bool LastSelftestOk { get; set; }
}
