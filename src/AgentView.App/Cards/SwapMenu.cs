using System;
using System.Linq;
using System.Windows.Controls;
using AgentView.Core.Types;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App.Cards;

/// <summary>The "캐릭터 교체" submenu of a session (band card and desktop character).</summary>
internal static class SwapMenu
{
    /// <summary>Null when the session has no assignment or there is no other character.</summary>
    internal static MenuItem? Build(BandModel model, UiText text, string? sid, Action<string> pick)
    {
        Assignment? own = model.Assignments.FirstOrDefault(a => a.Sid == sid);
        if (own is null)
        {
            return null;
        }

        var menu = new MenuItem { Header = text.Get(UiKeys.MenuSwap), Tag = "swap" };
        foreach (RosterEntry member in model.Roster.Where(r => !r.IsOrphan && r.CharId != own.CharId))
        {
            string charId = member.CharId;
            string name = model.Characters?.FirstOrDefault(c => c.CharId == charId)?.DisplayName ?? member.DisplayName ?? charId;
            if (model.Assignments.Any(a => a.CharId == charId))
            {
                name = text.Format(UiKeys.MenuSwapTaken, ("name", name));
            }

            var entry = new MenuItem { Header = name, Tag = charId };
            entry.Click += (_, _) => pick(charId);
            menu.Items.Add(entry);
        }

        return menu.HasItems ? menu : null;
    }
}
