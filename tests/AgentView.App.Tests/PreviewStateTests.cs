using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>TA5-1: button state and tooltip follow Engine.Preview (a fake preview here), never a UI-side rule.</summary>
public sealed class PreviewStateTests
{
    private static readonly UiText Text = new(Defaults.Strings);
    private static readonly TxResult Ok = new(true, null, 0);

    private static string S(string key) => Defaults.Strings.Strings[key];

    private static IReadOnlyDictionary<MenuAction, MenuEntry> Menu(BodyPlacement body, BandModel model, Dictionary<string, TxResult> byKind,
                                                                  List<Command>? calls = null) =>
        UnitMenuModel.Build(body, model, Defaults, c =>
        {
            calls?.Add(c);
            return byKind.TryGetValue(c.Kind, out TxResult? r) ? r : Ok;
        }, Text).ToDictionary(e => e.Action);

    private static BodyPlacement MikuMain(string? sid = "s1") => new("miku", sid, null, 1, 1, "work", UnitState.Working, 0);

    private static BandModel MikuWorking(IReadOnlyList<FurnitureView>? furniture = null) =>
        Model(new[] { R("miku", 1) }, new[] { Fx.S("s1", UnitState.Working) }, new[] { A("s1", "miku") }, furniture: furniture);

    [Fact]
    public void ActionState_OkIsEnabledWithTheLabel_RefusedIsDisabledWithTheReasonText()
    {
        ActionState ok = ActionStates.From(Ok, Text, UiKeys.ShopBuy);
        ActionState refused = ActionStates.From(new TxResult(false, "tx.insufficient_funds", 300), Text, UiKeys.ShopBuy);
        ActionState noReason = ActionStates.From(new TxResult(false, null, 0), Text, UiKeys.ShopBuy);

        Assert.Equal(new ActionState(true, S("ui.shop.buy")), ok);
        Assert.Equal(new ActionState(false, S("tx.insufficient_funds")), refused);
        Assert.Equal(new ActionState(false, S("command.unknown")), noReason);
    }

    [Fact]
    public void HudTooltip_AddsTheRefusalReasonUnderTheLabel()
    {
        Assert.Equal(S("ui.tray.dorm"), ActionStates.HudTooltip(Ok, Text, UiKeys.TrayDorm));
        string refused = ActionStates.HudTooltip(new TxResult(false, "dorm.busy", 0), Text, UiKeys.TrayDorm);
        Assert.StartsWith(S("ui.tray.dorm"), refused);
        Assert.EndsWith(S("dorm.busy"), refused);
    }

    [Fact]
    public void TA5_1_UnitMenu_RefusedPreviewDisablesTheEntryWithItsReason_OkEnables()
    {
        var calls = new List<Command>();
        var menu = Menu(MikuMain(), MikuWorking(), new() { [CommandKinds.Snack] = new TxResult(false, "tx.insufficient_funds", 50) }, calls);

        Assert.Equal(new ActionState(false, S("tx.insufficient_funds")), menu[MenuAction.Snack].State);
        Assert.Equal(new ActionState(true, S("ui.menu.pet")), menu[MenuAction.Pet].State);
        Assert.Equal(new ActionState(true, S("ui.menu.favorite")), menu[MenuAction.Favorite].State);
        Assert.Equal(new ActionState(true, S("ui.menu.rename")), menu[MenuAction.Rename].State);
        Assert.Equal(new ActionState(true, S("ui.menu.cheer")), menu[MenuAction.Cheer].State);
        Assert.Contains(calls, c => c == new Command(CommandKinds.Snack, "miku"));
        Assert.Contains(calls, c => c.Kind == CommandKinds.Rename && c.CharId == "miku" && c.Text == "miku");
        Assert.Contains(calls, c => c.Kind == CommandKinds.Cheer && c.TargetId == "s1#m1");
    }

    [Fact]
    public void TA5_1_CheerFollowsPreview_AndABodyWithoutSessionCannotCheer()
    {
        var refused = Menu(MikuMain(), MikuWorking(), new() { [CommandKinds.Cheer] = new TxResult(false, "cheer.not_working", 0) });
        var calls = new List<Command>();
        var idle = Menu(MikuMain(sid: null), Model(new[] { R("miku", 1) }), new(), calls);

        Assert.Equal(new ActionState(false, S("cheer.not_working")), refused[MenuAction.Cheer].State);
        Assert.False(idle[MenuAction.Cheer].State.Enabled);
        Assert.DoesNotContain(calls, c => c.Kind == CommandKinds.Cheer);
    }

    [Fact]
    public void Gift_DisabledWithNothingToGive_EnabledWhenAnOptionPreviewsOk_DisabledWithReasonWhenAllRefused()
    {
        BandModel empty = MikuWorking();
        BandModel withStoredSofa = MikuWorking(new[] { new FurnitureView("f9", "sofa", null, null, false) });

        Assert.Equal(new ActionState(false, S("ui.menu.gift_none")), Menu(MikuMain(), empty, new())[MenuAction.Gift].State);
        Assert.True(Menu(MikuMain(), withStoredSofa, new())[MenuAction.Gift].State.Enabled);
        Assert.Equal(new ActionState(false, S("gift.not_allowed")),
                     Menu(MikuMain(), withStoredSofa, new() { [CommandKinds.GiftFurniture] = new TxResult(false, "gift.not_allowed", 0) })[MenuAction.Gift].State);
    }
}
