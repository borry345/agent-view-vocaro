namespace AgentView.Core.Types;

/// <summary>What the menu depends on besides the target: dorm window available, where it opens, whether the character is on leave or a favorite.</summary>
public sealed record MenuContext(bool DormAvailable, MenuSurface Surface, bool OnLeave, bool Favorite = false);
