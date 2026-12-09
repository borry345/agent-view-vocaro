namespace AgentView.Core.Types;

/// <summary>Credited total and last seen ts of a message id (save seen_ids value [total, ts]).</summary>
public sealed record SeenIdEntry(long Total, long LastTs);
