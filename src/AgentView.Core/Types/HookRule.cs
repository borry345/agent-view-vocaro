namespace AgentView.Core.Types;

/// <summary>One mapping rule: event name, optional Notification kind and the R1 action name.</summary>
public sealed record HookRule(string Event, string? Kind, string Action);
