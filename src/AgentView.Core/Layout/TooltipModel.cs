using System;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>
/// F13 session tooltip text. Header = label · folder (a null card gets the unassigned name first); body = running tool, waiting
/// for subagents or the state name, then the stay time; footer = working rows over all rows. Tool names only (F15).
/// </summary>
public static class TooltipModel
{
    /// <summary>Builds the tooltip. <paramref name="session"/> may be null (resting cards have none).</summary>
    public static TooltipView Build(SessionCard card, SessionView? session, long nowMs, Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(text);

        string header = string.IsNullOrEmpty(card.FolderLabel) ? card.Label : card.Label + " · " + card.FolderLabel;
        if (card.IsNull)
        {
            header = text("null.name") + " " + header;
        }

        string? tool = session?.Units.FirstOrDefault(u => u.Aid is null)?.CurrentTool;
        string body;
        if (card.State is null)
        {
            body = text("state.idle");
        }
        else
        {
            string main;
            if (card.State == UnitState.Working && session?.SubagentWait == true)
            {
                main = text("ui.card.tooltip.subagent_wait");
            }
            else if (card.State == UnitState.Working && !string.IsNullOrEmpty(tool))
            {
                main = text("ui.card.tooltip.running").Replace("{tool}", tool, StringComparison.Ordinal);
            }
            else
            {
                main = text("state." + Bubbles.StateId(card.State.Value));
            }

            long minutes = Math.Max(0, (nowMs - card.StateSinceMs) / 60_000);
            body = main + " · " + text("ui.card.tooltip.stay").Replace("{minutes}", minutes.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        string? footer = null;
        if (card.Rows.Count > 0)
        {
            int working = card.Rows.Count(r => r.Dot == RowDot.Working);
            footer = text("ui.card.tooltip.subagents")
                .Replace("{working}", working.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{total}", card.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        return new TooltipView(header, body, footer);
    }
}
