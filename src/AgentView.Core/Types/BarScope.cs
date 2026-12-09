namespace AgentView.Core.Types;

/// <summary>Which characters the band shows (settings bar_scope).</summary>
public enum BarScope
{
    /// <summary>Only characters with a session or a recent off-duty card.</summary>
    SessionsOnly,

    /// <summary>Resting characters too.</summary>
    Everyone,
}
