namespace AgentView.Core.Types;

/// <summary>A furniture slot: slot_type floor|wall and zero-based index (save furniture[].placed).</summary>
public sealed record SlotRef(string SlotType, int Index);
