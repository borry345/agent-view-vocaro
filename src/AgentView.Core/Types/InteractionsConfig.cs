namespace AgentView.Core.Types;

/// <summary>interactions.json: streak window, per-action thresholds, cooldowns and rename length.</summary>
public sealed record InteractionsConfig(int SchemaVersion, int WindowMin, TalkRule Talk, SnackRule Snack, PetRule Pet,
                                        CheerRule Cheer, GiftRule Gift, RenameRule Rename);
