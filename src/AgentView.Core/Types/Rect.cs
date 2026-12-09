namespace AgentView.Core.Types;

/// <summary>A rectangle in DIU or pixels; Core's own so Core does not reference WPF.</summary>
public sealed record Rect(double X, double Y, double W, double H);
