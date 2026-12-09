namespace AgentView.Core.Types;

/// <summary>Conditions of one badge rule; a missing condition matches anything (R40).</summary>
public sealed record BadgeWhen(string? Kind = null, string? State = null, bool? Error = null, string? ExitCause = null,
                               bool? SubagentWait = null, bool? CompleteEffect = null)
{
    /// <summary>True for the unconditional fallback rule.</summary>
    public bool IsEmpty => this == new BadgeWhen();
}
