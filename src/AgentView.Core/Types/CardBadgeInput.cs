namespace AgentView.Core.Types;

/// <summary>Input of the badge rules (R40): everything a badges.json rule may test.</summary>
public sealed record CardBadgeInput(CardKind Kind, UnitState? State, bool Error, ExitCause? ExitCause, bool SubagentWait,
                                    bool CompleteEffect);
