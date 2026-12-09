namespace AgentView.Core.Types;

/// <summary>Display view of one owned (non-orphan) furniture instance; Placed null = in storage.</summary>
public sealed record FurnitureView(string Iid, string DefId, SlotRef? Placed, string? OwnerChar, bool IsDefault);
