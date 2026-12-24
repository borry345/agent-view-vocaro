using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One chatter line: kind chat|praise|prank|solo, the speaker's emote and the emotes the partner may answer with (none for solo).</summary>
public sealed record ChatterLine(string Kind, string Icon, IReadOnlyList<string>? Reply, int? MinStage);
