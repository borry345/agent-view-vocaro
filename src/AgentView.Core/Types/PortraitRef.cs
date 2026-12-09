namespace AgentView.Core.Types;

/// <summary>Which portrait a card shows.</summary>
public sealed record PortraitRef(string? CharId, string SkinId, bool GrayTint);
