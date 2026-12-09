namespace AgentView.Core.Types;

/// <summary>Why a session went off duty by itself (R42): the agent process vanished while working or waiting (Unplugged), or by an
/// ordinary end (Normal).</summary>
public enum ExitCause
{
    Normal,
    Unplugged,
}
