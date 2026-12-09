namespace AgentView.Core.Types;

/// <summary>Session tooltip text (F13): header, body and an optional footer.</summary>
public sealed record TooltipView(string Header, string Body, string? Footer);
