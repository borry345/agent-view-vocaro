namespace AgentView.Core.Types;

/// <summary>A watched agent process ended or was found gone (R42).</summary>
public sealed record AgentExit(string Sid, int Pid, long DetectedAtMs);
