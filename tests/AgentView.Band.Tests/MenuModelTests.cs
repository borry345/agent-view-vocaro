using System.Linq;
using AgentView.Core.Control;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>F22 6단계 menu: band = session / character / tuck, dorm and desktop = session / actions / character.</summary>
public sealed class MenuModelTests
{
    private static MenuContext Band(bool dorm = true) => new(dorm, MenuSurface.Band, false);

    private static string[] Ids(MenuSpec s, string group) => s.Groups.Single(g => g.Id == group).Items.Select(i => i.Id).ToArray();

    private static string[] Groups(MenuSpec s) => s.Groups.Select(g => g.Id).ToArray();

    private static MenuItem Item(MenuSpec s, string id) => s.Groups.SelectMany(g => g.Items).Single(i => i.Id == id);

    private static MenuTarget Real(bool calling = false, UnitState state = UnitState.Working, int? pid = 10, string? callAid = null) =>
        MenuTarget.From(Card("s1", state) with { Calling = calling, HostPid = pid, CallAid = callAid, FolderLabel = "proj" });

    [Fact]
    public void Band_real_session_card_has_session_character_and_tuck_groups_only()
    {
        MenuSpec s = MenuModel.Build(Real(), null, Band());
        Assert.Equal(new[] { "session", "character", "tuck" }, Groups(s));
        Assert.Equal(new[] { "header", "terminal" }, Ids(s, "session"));
        Assert.Equal(new[] { "show_in_dorm" }, Ids(s, "character"));
        Assert.Equal(new[] { "tuck_away" }, Ids(s, "tuck"));
        Assert.False(Item(s, "header").Selectable);
        Assert.Equal("terminal", s.DefaultItemId);
    }

    [Fact]
    public void Calling_card_gets_reply_first_and_it_is_the_default()
    {
        MenuSpec s = MenuModel.Build(Real(calling: true, state: UnitState.Asking), null, Band());
        Assert.Equal(new[] { "header", "reply", "terminal" }, Ids(s, "session"));
        Assert.Equal("reply", s.DefaultItemId);
    }

    [Fact]
    public void Terminal_needs_a_host_pid_and_a_live_session()
    {
        Assert.False(Item(MenuModel.Build(Real(pid: null), null, Band()), "terminal").Enabled);
        Assert.False(Item(MenuModel.Build(Real(state: UnitState.OffDuty), null, Band()), "terminal").Enabled);
        Assert.True(Item(MenuModel.Build(Real(), null, Band()), "terminal").Enabled);
    }

    [Fact]
    public void Show_in_dorm_follows_dorm_availability_and_the_default_skips_disabled_items()
    {
        MenuSpec s = MenuModel.Build(Real(pid: null), null, Band(dorm: false));
        Assert.False(Item(s, "show_in_dorm").Enabled);
        Assert.Equal("tuck_away", s.DefaultItemId);
    }

    [Fact]
    public void Null_card_has_session_and_tuck_but_no_character_group()
    {
        MenuTarget nul = MenuTarget.From(Card("s1", UnitState.Working, isNull: true) with { HostPid = 5 });
        MenuSpec s = MenuModel.Build(nul, null, Band());
        Assert.Equal(new[] { "session", "tuck" }, Groups(s));
        Assert.Equal(new[] { "header", "terminal" }, Ids(s, "session"));
    }

    [Fact]
    public void Resting_card_has_a_header_the_dorm_item_and_tuck()
    {
        MenuTarget idle = MenuTarget.From(Card(null, null, charId: "mikku"));
        MenuSpec s = MenuModel.Build(idle, null, Band());
        Assert.Equal(new[] { "session", "character", "tuck" }, Groups(s));
        Assert.Equal(new[] { "header" }, Ids(s, "session"));
        Assert.Equal("show_in_dorm", s.DefaultItemId);
    }

    [Fact]
    public void Dorm_surface_has_actions_and_character_items_and_cheer_only_while_working()
    {
        var ctx = new MenuContext(true, MenuSurface.Dorm, false);
        MenuSpec working = MenuModel.Build(Real(), null, ctx);
        Assert.Equal(new[] { "session", "actions", "character" }, Groups(working));
        Assert.Equal(new[] { "snack", "rename", "pet", "gift", "cheer" }, Ids(working, "actions"));
        Assert.Equal(new[] { "affection", "favorite", "on_leave" }, Ids(working, "character"));
        Assert.True(Item(working, "cheer").Enabled);
        Assert.False(Item(MenuModel.Build(Real(state: UnitState.Humming), null, ctx), "cheer").Enabled);
        Assert.False(Item(working, "affection").Selectable);
    }

    [Fact]
    public void Desktop_menu_has_the_actions_and_the_character_items()
    {
        var desk = new MenuContext(false, MenuSurface.Desktop, false);
        MenuSpec spec = MenuModel.Build(Real(calling: true, state: UnitState.Asking), null, desk);
        Assert.Equal(new[] { "session", "actions", "character" }, Groups(spec));
        Assert.Equal(new[] { "talk", "snack", "pet", "gift", "cheer", "bonk" }, Ids(spec, "actions"));
        Assert.Equal(new[] { "favorite", "rename" }, Ids(spec, "character"));
        Assert.Contains("reply", Ids(spec, "session"));
        Assert.False(Item(spec, "cheer").Enabled);
        Assert.True(Item(MenuModel.Build(Real(), null, desk), "cheer").Enabled);
        Assert.Equal("ui.menu.favorite", Item(spec, "favorite").LabelKey);
        Assert.Equal("ui.menu.unfavorite", Item(MenuModel.Build(Real(), null, desk with { Favorite = true }), "favorite").LabelKey);
        MenuTarget temporary = MenuTarget.From(Card("s1", UnitState.Asking, isNull: true) with { Calling = true });
        Assert.Equal(new[] { "session" }, Groups(MenuModel.Build(temporary, null, desk)));
    }

    [Fact]
    public void The_null_body_has_the_session_group_only()
    {
        MenuTarget nul = MenuTarget.From(Card("s1", UnitState.Working, isNull: true) with { HostPid = 5 });
        Assert.Equal(new[] { "session" }, Groups(MenuModel.Build(nul, null, new MenuContext(true, MenuSurface.Dorm, false))));
    }

    [Fact]
    public void On_leave_item_label_switches_with_the_flag()
    {
        MenuSpec off = MenuModel.Build(Real(), null, new MenuContext(true, MenuSurface.Dorm, false));
        MenuSpec on = MenuModel.Build(Real(), null, new MenuContext(true, MenuSurface.Dorm, true));
        Assert.Equal("ui.menu.on_leave", Item(off, "on_leave").LabelKey);
        Assert.Equal("ui.menu.return_from_leave", Item(on, "on_leave").LabelKey);
    }

    [Fact]
    public void Affection_label_is_max_when_the_character_is_maxed()
    {
        var ctx = new MenuContext(true, MenuSurface.Dorm, false);
        var maxed = new CharacterView("mikku", "미쿠", "default", 0, MoodBand.Mid, 1, 4, true, 0);
        Assert.Equal("ui.menu.affection_max", Item(MenuModel.Build(Real(), maxed, ctx), "affection").LabelKey);
        Assert.Equal("ui.menu.affection", Item(MenuModel.Build(Real(), null, ctx), "affection").LabelKey);
    }
}
