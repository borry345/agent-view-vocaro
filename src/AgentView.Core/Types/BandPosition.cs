namespace AgentView.Core.Types;

/// <summary>Saved band position in physical pixels on a named screen.</summary>
public sealed record BandPosition(string ScreenName, int X, int Y);
