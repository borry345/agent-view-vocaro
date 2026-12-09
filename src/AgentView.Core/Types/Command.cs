namespace AgentView.Core.Types;

/// <summary>A UI command for Engine.Command (provisional shape: Kind is a command name such as buy_furniture).</summary>
public sealed record Command(string Kind, string? CharId = null, string? TargetId = null, string? Text = null,
                             int Quantity = 1, SlotRef? Slot = null);
