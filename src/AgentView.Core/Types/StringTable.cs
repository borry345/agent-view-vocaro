using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>strings.ko.json: every display string by key.</summary>
public sealed record StringTable(int SchemaVersion, IReadOnlyDictionary<string, string> Strings);
