using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.Core.Control;

/// <summary>
/// F22 6단계: the unified right-click menu. Band = session / character / tuck; Dorm = session / actions / character; Desktop = session / actions (talk, snack, pet, gift, cheer, bonk) / character (favorite, rename).
/// Whether an item is enabled right now beyond these rules (Engine.Preview) is the App's job.
/// </summary>
public static class MenuModel
{
    /// <summary>Builds the menu of a target.</summary>
    public static MenuSpec Build(MenuTarget target, CharacterView? ch, MenuContext ctx)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(ctx);
        bool real = target.CharId is not null && !target.IsNull;
        bool hasSession = target.Kind == CardKind.Session && target.Sid is not null;
        var groups = new List<MenuGroup>();

        var session = new List<MenuItem> { Item("header", "ui.card.menu.header", true, false) };
        if (hasSession)
        {
            if (target.Calling)
            {
                session.Add(Item("reply", "ui.card.menu.reply"));
            }

            session.Add(Item("terminal", "ui.card.menu.terminal", target.HostPid is not null && !target.OffDuty));
        }

        if (hasSession || ctx.Surface == MenuSurface.Band)
        {
            groups.Add(new MenuGroup("session", session));
        }

        if (ctx.Surface == MenuSurface.Band)
        {
            if (real)
            {
                groups.Add(new MenuGroup("character", new[] { Item("show_in_dorm", "ui.card.menu.show_in_dorm", ctx.DormAvailable) }));
            }

            groups.Add(new MenuGroup("tuck", new[] { Item("tuck_away", "ui.card.menu.tuck") }));
        }
        else if (real && ctx.Surface == MenuSurface.Desktop)
        {
            groups.Add(new MenuGroup("actions", new[]
            {
                Item("talk", "ui.menu.talk"),
                Item("snack", "ui.menu.snack"),
                Item("pet", "ui.menu.pet"),
                Item("gift", "ui.menu.gift"),
                Item("cheer", "ui.menu.cheer", target.State == UnitState.Working),
                Item("bonk", "ui.menu.bonk"),
            }));
            groups.Add(new MenuGroup("character", new[] { Favorite(ctx), Item("rename", "ui.menu.rename") }));
        }
        else if (real)
        {
            groups.Add(new MenuGroup("actions", new[]
            {
                Item("snack", "ui.menu.snack"),
                Item("rename", "ui.menu.rename"),
                Item("pet", "ui.menu.pet"),
                Item("gift", "ui.menu.gift"),
                Item("cheer", "ui.menu.cheer", target.State == UnitState.Working),
            }));
            groups.Add(new MenuGroup("character", new[]
            {
                Item("affection", ch?.AffectionMax == true ? "ui.menu.affection_max" : "ui.menu.affection", true, false),
                Favorite(ctx),
                Item("on_leave", ctx.OnLeave ? "ui.menu.return_from_leave" : "ui.menu.on_leave"),
            }));
        }

        return new MenuSpec(groups, DefaultOf(groups, target.Calling));
    }

    private static MenuItem Item(string id, string key, bool enabled = true, bool selectable = true) => new(id, key, enabled, selectable);

    private static MenuItem Favorite(MenuContext ctx) => Item("favorite", ctx.Favorite ? "ui.menu.unfavorite" : "ui.menu.favorite");

    private static string? DefaultOf(IReadOnlyList<MenuGroup> groups, bool calling)
    {
        string? first = null;
        foreach (MenuGroup g in groups)
        {
            foreach (MenuItem i in g.Items)
            {
                if (calling && i.Id == "reply" && i.Enabled)
                {
                    return "reply";
                }

                if (first is null && i.Enabled && i.Selectable)
                {
                    first = i.Id;
                }
            }
        }

        return first;
    }
}
