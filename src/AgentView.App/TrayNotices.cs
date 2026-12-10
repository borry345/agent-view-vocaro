using System;
using System.Linq;
using AgentView.Core.Layout;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>
/// The tray icon badge (F13, 5a R28): the only signal while the band is hidden. No OS notification is ever shown (R13-46).
/// </summary>
internal static class TrayNotices
{
    /// <summary>Badge value for an unresolved app issue; the tray draws it as a warning sign.</summary>
    public const string Warning = "warning";

    /// <summary>While hidden: Warning for an unresolved app issue, else the R20 bubble of the most urgent waiting unit
    /// (permission before asking), else null (plain icon). Always null while the band is visible.</summary>
    public static string? Badge(BandModel model, bool bandHidden, int unresolvedIssues, UiConfig ui)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!bandHidden)
        {
            return null;
        }

        if (unresolvedIssues > 0)
        {
            return Warning;
        }

        var states = model.Sessions.SelectMany(s => s.Units.Select(u => u.Aid is null ? s.DisplayState ?? s.MainState : u.State)).ToList();
        if (states.Contains(UnitState.Permission))
        {
            return Bubbles.BubbleFor(UnitState.Permission, ui);
        }

        return states.Contains(UnitState.Asking) ? Bubbles.BubbleFor(UnitState.Asking, ui) : null;
    }
}
