namespace AgentView.Core.Types;

/// <summary>One process in a hook's parent chain; CtMs is the creation time in Unix ms, null when it could not be read (R42).</summary>
public readonly record struct AncestorRef(int Pid, long? CtMs);
