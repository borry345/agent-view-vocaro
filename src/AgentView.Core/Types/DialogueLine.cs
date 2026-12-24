using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One dialogue line candidate (emotes shown one after another) with optional stage, mood band and state conditions.</summary>
public sealed record DialogueLine(string Action, string Reaction, IReadOnlyList<string> Icons, int? MinStage, int? MaxStage,
                                  string? MoodBand, string? State);
