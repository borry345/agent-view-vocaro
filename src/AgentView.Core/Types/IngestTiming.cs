namespace AgentView.Core.Types;

/// <summary>Event file retention and message id dedupe window in days.</summary>
public sealed record IngestTiming(int EventRetentionDays, int DedupeWindowDays);
