namespace AgentView.Core.Types;

/// <summary>Outcome of SaveStore.Load.</summary>
public enum LoadStatus
{
    Ok,
    Restored,
    Fresh,
    TooNew,
}
