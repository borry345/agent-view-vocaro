namespace AgentView.Core.Types;

/// <summary>Save debounce and maximum delay in seconds (N5).</summary>
public sealed record SaveTiming(int DebounceSec, int MaxDelaySec, int RetrySec = 15);
