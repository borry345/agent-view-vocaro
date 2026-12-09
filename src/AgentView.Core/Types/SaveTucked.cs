using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Tucked cards: real characters by char_id, null cards by sid (F13).</summary>
public sealed class SaveTucked
{
    /// <summary>Tucked character ids.</summary>
    public List<string> Chars { get; set; } = new();

    /// <summary>Tucked null session ids.</summary>
    public List<string> NullSids { get; set; } = new();
}
