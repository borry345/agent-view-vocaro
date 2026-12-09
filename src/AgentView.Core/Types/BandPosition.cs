namespace AgentView.Core.Types;

/// <summary>Saved band bottom edge in physical pixels on a named screen (the band always sits at the right edge).</summary>
public sealed record BandPosition(string ScreenName, int Bottom);
