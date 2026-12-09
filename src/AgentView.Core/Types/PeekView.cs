namespace AgentView.Core.Types;

/// <summary>The peek alert to draw: the longest waiting caller, the others' count, shown or tucked in, and the next boundary.</summary>
public sealed record PeekView(string Sid, PortraitRef Portrait, string IconKey, string Label, string? CallAid, int OthersCount,
                              bool Shown, long NextChangeMs);
