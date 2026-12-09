using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Game;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>The six unit menu actions (F13).</summary>
internal enum MenuAction
{
    Snack,
    Rename,
    Favorite,
    Pet,
    Gift,
    Cheer,
}

/// <summary>One menu entry: the command it sends (null = opens a sub view: rename dialog, gift list) and its state.</summary>
internal sealed record MenuEntry(MenuAction Action, Command? Command, ActionState State);

/// <summary>One gift list row (snack item or stored furniture) with its previewed state.</summary>
internal sealed record GiftOption(string Label, Command Command, ActionState State);

/// <summary>
/// Window-free model of the unit menu: every entry's enabled flag and tooltip come from Engine.Preview (TA5-1), called once
/// when the menu opens. Rename previews the current name; gift is enabled when any gift option previews Ok.
/// </summary>
internal static class UnitMenuModel
{
    /// <summary>Builds the six entries for a real character's body.</summary>
    public static IReadOnlyList<MenuEntry> Build(BodyPlacement body, BandModel model, GameData data, Func<Command, TxResult> preview, UiText text)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(preview);
        string charId = body.CharId ?? throw new ArgumentException("The null character has no menu.", nameof(body));
        string name = model.Characters?.FirstOrDefault(c => c.CharId == charId)?.DisplayName ?? charId;

        MenuEntry Simple(MenuAction action, Command command, string labelKey) =>
            new(action, command, ActionStates.From(preview(command), text, labelKey));

        var entries = new List<MenuEntry>
        {
            Simple(MenuAction.Snack, new Command(CommandKinds.Snack, charId), UiKeys.MenuSnack),
            new(MenuAction.Rename, null, ActionStates.From(preview(new Command(CommandKinds.Rename, charId, Text: name)), text, UiKeys.MenuRename)),
            Simple(MenuAction.Favorite, new Command(CommandKinds.Favorite, charId), UiKeys.MenuFavorite),
            Simple(MenuAction.Pet, new Command(CommandKinds.Pet, charId), UiKeys.MenuPet),
        };

        IReadOnlyList<GiftOption> gifts = GiftOptions(charId, model, data, preview, text);
        GiftOption? firstOk = gifts.FirstOrDefault(g => g.State.Enabled);
        ActionState giftState = firstOk is not null
            ? new ActionState(true, text.Get(UiKeys.MenuGift))
            : new ActionState(false, gifts.Count == 0 ? text.Get(UiKeys.MenuGiftNone) : gifts[0].State.Tooltip);
        entries.Add(new MenuEntry(MenuAction.Gift, null, giftState));

        string? target = CheerTarget(body, model);
        Command cheer = new(CommandKinds.Cheer, charId, target);
        entries.Add(target is null
            ? new MenuEntry(MenuAction.Cheer, cheer, new ActionState(false, text.Get("cheer.not_working")))
            : Simple(MenuAction.Cheer, cheer, UiKeys.MenuCheer));
        return entries;
    }

    /// <summary>Snack items in stock and stored unowned furniture, each previewed as a gift to charId.</summary>
    public static IReadOnlyList<GiftOption> GiftOptions(string charId, BandModel model, GameData data, Func<Command, TxResult> preview, UiText text)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(text);
        var options = new List<GiftOption>();
        foreach (ItemDef item in data.Items.Items)
        {
            long count = model.Items is not null && model.Items.TryGetValue(item.Id, out long n) ? n : 0;
            if (count <= 0)
            {
                continue;
            }

            var command = new Command(CommandKinds.Gift, charId, item.Id);
            string label = text.Format(UiKeys.MenuGiftItem, ("name", text.Get(item.NameKey)), ("count", count.ToString(CultureInfo.InvariantCulture)));
            options.Add(new GiftOption(label, command, ActionStates.From(preview(command), text, UiKeys.MenuGift)));
        }

        foreach (FurnitureView f in (model.Furniture ?? Array.Empty<FurnitureView>()).Where(f => f.Placed is null && f.OwnerChar is null && !f.IsDefault))
        {
            FurnitureDef? def = data.Furniture.Furniture.FirstOrDefault(d => d.Id == f.DefId);
            var command = new Command(CommandKinds.GiftFurniture, charId, f.Iid);
            options.Add(new GiftOption(def is null ? f.DefId : text.Get(def.NameKey), command, ActionStates.From(preview(command), text, UiKeys.MenuGift)));
        }

        return options;
    }

    /// <summary>R9 unit instance id of the clicked unit, or null for a body without a session.</summary>
    public static string? CheerTarget(BodyPlacement body, BandModel model)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(model);
        if (body.Sid is null)
        {
            return null;
        }

        return body.Aid is null
            ? UnitIds.MainInstanceId(body.Sid, model.Assignments.FirstOrDefault(a => a.Sid == body.Sid)?.AssignSeq ?? 1)
            : UnitIds.SubInstanceId(body.Sid, body.Aid);
    }
}
