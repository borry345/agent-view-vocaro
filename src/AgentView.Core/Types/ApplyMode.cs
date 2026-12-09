namespace AgentView.Core.Types;

/// <summary>How SessionTracker applies input: state only, catch-up or live.</summary>
public enum ApplyMode
{
    State,
    Catchup,
    Live,
}
