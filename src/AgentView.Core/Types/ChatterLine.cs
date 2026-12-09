namespace AgentView.Core.Types;

/// <summary>One chatter line: kind chat|praise|prank|solo.</summary>
public sealed record ChatterLine(string Kind, string Icon, string TextKey, int? MinStage);
