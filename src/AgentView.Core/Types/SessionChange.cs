namespace AgentView.Core.Types;

/// <summary>
/// A session change. State is the new state for State/Opened changes. PrevState is the main state right before a Closed
/// change (F12 off-duty settlement vs. discard); null for other kinds.
/// </summary>
public sealed record SessionChange(ChangeKind Kind, string Sid, string? Aid, long Ts, UnitState? State = null, UnitState? PrevState = null,
                            ExitCause? ExitCause = null);
