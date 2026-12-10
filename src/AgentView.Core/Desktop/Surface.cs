namespace AgentView.Core.Desktop;

/// <summary>One walkable horizontal piece in screen pixels. OwnerId 0 is the floor, otherwise the window that carries it.</summary>
public sealed record Surface(double Left, double Right, double Y, long OwnerId);

/// <summary>A visible top level window in screen pixels.</summary>
public sealed record WindowRect(long Id, double Left, double Top, double Right, double Bottom);

/// <summary>Work area of the primary monitor in screen pixels.</summary>
public sealed record DesktopBounds(double Left, double Top, double Right, double Bottom);
