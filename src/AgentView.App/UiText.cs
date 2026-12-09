using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>
/// Every on-screen string comes from strings.ko.json through this class. A missing key shows the key itself (never throws),
/// so keys requested from the data owner are visible until they are added. Placeholders use the data form "{name}".
/// </summary>
internal sealed class UiText
{
    private readonly IReadOnlyDictionary<string, string> _strings;

    /// <summary>Wraps the loaded string table.</summary>
    public UiText(StringTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _strings = table.Strings;
    }

    /// <summary>Text for key, or the key itself when the table has no such entry.</summary>
    public string Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _strings.TryGetValue(key, out string? value) ? value : key;
    }

    /// <summary>True when the table defines key.</summary>
    public bool Has(string key) => _strings.ContainsKey(key);

    /// <summary>Text for key with each "{name}" replaced by its value (unknown placeholders stay as they are).</summary>
    public string Format(string key, params (string Name, string Value)[] args)
    {
        string text = Get(key);
        foreach ((string name, string value) in args)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }
}
