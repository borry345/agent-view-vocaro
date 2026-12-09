using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>dialogue.json: dialogue sets by id.</summary>
public sealed record DialogueData(int SchemaVersion, IReadOnlyDictionary<string, IReadOnlyList<DialogueLine>> Sets);
