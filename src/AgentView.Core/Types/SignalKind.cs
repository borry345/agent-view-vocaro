namespace AgentView.Core.Types;

/// <summary>Kinds of auxiliary transcript signals.</summary>
public enum SignalKind
{
    Activity,
    AskOpen,
    AskClose,
    TurnEnd,
    Interrupted,
    Denied,
    ToolOpen,
    ToolClose,
}
