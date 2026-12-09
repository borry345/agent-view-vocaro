using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One pool character row (F4).</summary>
public sealed record CharacterDef(string Id, string NameKey, string DefaultSkin, IReadOnlyList<SkinDef> Skins,
                                  string SpriteDir, string CreditGroup, string DialogueSet);
