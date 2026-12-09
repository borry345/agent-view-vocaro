namespace AgentView.Core.Types;

/// <summary>Polling periods in seconds (detection polls must be 2..5, R13).</summary>
public sealed record PollConfig(int EventsSec, int TranscriptsSec, int DirMtimeSec, int TreeWalkSec,
                                int HookStatusSec, int GameTickSec);
