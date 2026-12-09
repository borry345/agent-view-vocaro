using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Cards to draw from top to bottom, the hidden count and the HUD.</summary>
public sealed record BandCards(IReadOnlyList<SessionCard> Visible, int OverflowCount, HudModel Hud,
                               IReadOnlyList<KeyValuePair<string, int>>? OverflowStates = null,
                               IReadOnlyList<SessionCard>? Members = null, BandStackResult? Stack = null);
