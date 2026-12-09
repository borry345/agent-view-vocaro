using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>characters.json: character pool and the null character.</summary>
public sealed record CharactersData(int SchemaVersion, IReadOnlyList<CharacterDef> Characters, NullCharacterDef NullCharacter);
