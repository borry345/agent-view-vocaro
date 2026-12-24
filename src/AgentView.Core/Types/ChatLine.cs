namespace AgentView.Core.Types;

/// <summary>One chat picked by Chatter: CharA shows the emote Icon, then CharB answers with the emote Reply. Both are null when solo.</summary>
public sealed record ChatLine(string Kind, string Icon, string? Reply, string CharA, string? CharB);
