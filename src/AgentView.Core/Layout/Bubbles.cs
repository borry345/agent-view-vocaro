using System;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R20 bubble table lookup and the data spelling of unit states (strings state.&lt;id&gt;, ui.json bubble keys).</summary>
public static class Bubbles
{
    /// <summary>Data spelling of a unit state: working, asking, permission, humming, bored, off_duty.</summary>
    public static string StateId(UnitState state) => state switch
    {
        UnitState.Working => "working",
        UnitState.Asking => "asking",
        UnitState.Permission => "permission",
        UnitState.Humming => "humming",
        UnitState.Bored => "bored",
        UnitState.OffDuty => "off_duty",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown unit state."),
    };

    /// <summary>Bubble text for state from ui.json bubble (R20); null when the table maps the state to null, empty or nothing.</summary>
    public static string? BubbleFor(UnitState state, UiConfig ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        return ui.Bubble.TryGetValue(StateId(state), out string? text) && !string.IsNullOrEmpty(text) ? text : null;
    }
}
