using System;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>Enabled flag and tooltip of one UI action, decided from Engine.Preview (TA5-1).</summary>
internal sealed record ActionState(bool Enabled, string Tooltip);

/// <summary>
/// Maps an Engine.Preview result to button state (TA5-1): Ok = enabled with the action label as tooltip; refused = disabled
/// with the ReasonKey text as tooltip. The UI never decides availability itself; Preview does not predict reactions
/// (a talk that will be refused is still Ok).
/// </summary>
internal static class ActionStates
{
    /// <summary>Fallback reason when a refusal carries no ReasonKey.</summary>
    public const string UnknownReasonKey = "command.unknown";

    /// <summary>State of an action whose label is the strings value of labelKey.</summary>
    public static ActionState From(TxResult preview, UiText text, string labelKey)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(text);
        return preview.Ok ? new ActionState(true, text.Get(labelKey)) : new ActionState(false, text.Get(preview.ReasonKey ?? UnknownReasonKey));
    }

    /// <summary>HUD entry tooltip: the label, plus the refusal reason of the previewed action on a second line.</summary>
    public static string HudTooltip(TxResult preview, UiText text, string labelKey)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(text);
        string label = text.Get(labelKey);
        return preview.Ok ? label : label + Environment.NewLine + text.Get(preview.ReasonKey ?? UnknownReasonKey);
    }
}
