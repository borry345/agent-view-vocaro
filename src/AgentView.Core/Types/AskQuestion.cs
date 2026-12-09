using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One AskUserQuestion question and its option labels. Memory only (F15).</summary>
public sealed record AskQuestion(string Text, IReadOnlyList<string> Options);
