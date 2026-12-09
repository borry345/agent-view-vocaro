namespace AgentView.Core.Types;

/// <summary>One dialogue line candidate with optional stage, mood band and state conditions.</summary>
public sealed record DialogueLine(string Action, string Reaction, string LineKey, int? MinStage, int? MaxStage,
                                  string? MoodBand, string? State);
