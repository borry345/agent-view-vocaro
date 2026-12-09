namespace AgentView.Core.Types;

/// <summary>One chatter line picked by Chatter (provisional shape).</summary>
public sealed record ChatLine(string Kind, string Icon, string TextKey, string CharA, string? CharB);
