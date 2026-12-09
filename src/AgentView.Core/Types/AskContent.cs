using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>What an open AskUserQuestion shows. Memory only: never saved, logged or written (F15).</summary>
public sealed record AskContent(string Sid, string? Aid, string ToolUseId, IReadOnlyList<AskQuestion> Questions);
