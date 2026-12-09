namespace AgentView.Core.Types;

/// <summary>Why an assignment happened; decides cut_at_ms (K1).</summary>
public enum AssignOrigin
{
    LiveNew,
    Resumed,
    StartupInflight,
    Reopen,
}
