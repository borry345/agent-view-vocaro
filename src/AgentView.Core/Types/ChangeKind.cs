namespace AgentView.Core.Types;

/// <summary>Kinds of session changes emitted by SessionTracker.</summary>
public enum ChangeKind
{
    Opened,
    State,
    UnitAdded,
    UnitRemoved,
    Closed,
    TurnEnd,
    FirstWait,
    TurnCompleted,
}
