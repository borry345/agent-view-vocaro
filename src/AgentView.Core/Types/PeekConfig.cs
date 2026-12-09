namespace AgentView.Core.Types;

/// <summary>timing.peek_period_sec and timing.peek_show_sec.</summary>
public sealed record PeekConfig(int PeriodSec, int ShowSec);
