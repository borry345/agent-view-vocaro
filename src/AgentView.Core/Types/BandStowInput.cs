namespace AgentView.Core.Types;

/// <summary>Facts the stow decision reads: where the press began, whether it was a click, and the first movement vector.</summary>
public sealed record BandStowInput(bool Stowed, bool Locked, bool OnPeek, bool IsClick, double Dx, double Dy);
