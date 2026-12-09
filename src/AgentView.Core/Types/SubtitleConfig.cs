namespace AgentView.Core.Types;

/// <summary>Subtitle display seconds, queue cap and the 'and N more' template key.</summary>
public sealed record SubtitleConfig(int DisplaySec, int QueueMax, string MoreKey);
