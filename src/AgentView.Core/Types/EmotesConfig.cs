using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>emotes.json (F10, F9): emote name to the glyph shown in the bubble.</summary>
public sealed record EmotesConfig(int SchemaVersion, IReadOnlyDictionary<string, string> Emotes);
