namespace AgentView.Core.Types;

/// <summary>Runtime facts of the peek alert kept by the App: period start, stow/hide state, response window, fullscreen app in front.</summary>
public sealed record PeekClock(long? T0Ms, bool Stowed, bool BandHidden, bool ResponseOpen, bool FullscreenFront);
