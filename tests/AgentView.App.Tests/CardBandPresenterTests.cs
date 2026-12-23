using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using AgentView.App.Cards;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App.Tests;

/// <summary>F13·F22: the real model (BandModel) reaches the card band with its tooltip and right-click menu (TA13).</summary>
public sealed class CardBandPresenterTests
{
    private const long Now = 600_000;

    private sealed class Spy : IBandActions
    {
        public void Assign(string sid, string charId) => Calls.Add("assign:" + sid + ":" + charId);

        public List<string> Calls { get; } = new();

        public void Reply(string sid, string? aid) => Calls.Add("reply:" + sid + ":" + aid);

        public void OpenTerminal(int pid) => Calls.Add("terminal:" + pid);

        public void ShowInDorm(string charId) => Calls.Add("dorm:" + charId);

        public void Tuck(string key) => Calls.Add("tuck:" + key);

        public void ToggleTree(string sid) => Calls.Add("tree:" + sid);
    }

    private static void Sta(Action<GameData, UiText> body)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var (data, _) = GameDataLoader.Load(Path.Combine(Path.GetTempPath(), "agentview-no-override"));
                body(data, new UiText(data.Strings));
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static BandModel Model(params SessionView[] sessions) =>
        new(1240, 1, 0, new[] { new RosterEntry("hatsune_miku", 1, 0, "default", null, false) }, sessions,
            sessions.Select(s => new Assignment(s.Sid, "hatsune_miku", 0, 1, null)).ToList(), new List<string>(), "favorite_affection", null, null);

    private static SessionView Working(string sid, string cwd, int? pid = null, string? tool = null) =>
        new(sid, cwd, UnitState.Working, 1000,
            new List<UnitStateView> { new(sid, null, 1, UnitState.Working, 1000, null, 1000, null, false, tool) },
            false, UnitState.Working, pid, false, false, null, null);

    private static BandUiState Ui() =>
        new(BarScope.SessionsOnly, LabelSource.Folder, new HashSet<string>(), new HashSet<string>(), double.PositiveInfinity, false, 0);

    private static IEnumerable<FrameworkElement> Walk(DependencyObject root)
    {
        if (root is FrameworkElement e)
        {
            yield return e;
        }

        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject next)
            {
                foreach (FrameworkElement found in Walk(next))
                {
                    yield return found;
                }
            }
        }
    }

    private static FrameworkElement CardOf(FrameworkElement band) => Walk(band).First(e => e.Uid == "card");

    [Fact]
    public void SessionOfTheModel_BecomesACard_LabelledByFolder() => Sta((data, text) =>
    {
        var built = CardBandPresenter.Build(Model(Working("s1", @"C:\work\agentview")), Now, data, Ui(), text, new Spy());

        Assert.Single(built.Cards.Visible);
        Assert.Equal("agentview", ((TextBlock)Walk(built.Element).First(e => e.Uid == "label")).Text);
    });

    [Fact]
    public void Tooltip_ComesFromTheTooltipModel_WithTheRunningTool() => Sta((data, text) =>
    {
        var built = CardBandPresenter.Build(Model(Working("s1", @"C:\work\agentview", tool: "Edit")), Now, data, Ui(), text, new Spy());

        var tip = (ToolTip)CardOf(built.Element).ToolTip;
        string shown = string.Join("|", Walk((DependencyObject)tip.Content).OfType<TextBlock>().Select(t => t.Text));
        Assert.Contains("agentview", shown, StringComparison.Ordinal);
        Assert.Contains("Edit", shown, StringComparison.Ordinal);
    });

    [Fact]
    public void Menu_HasTerminalForASessionWithAHostPid_AndRunsIt() => Sta((data, text) =>
    {
        var spy = new Spy();
        var built = CardBandPresenter.Build(Model(Working("s1", @"C:\work\agentview", pid: 4242)), Now, data, Ui(), text, spy);

        var menu = CardOf(built.Element).ContextMenu!;
        MenuItem terminal = menu.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "terminal");
        Assert.True(terminal.IsEnabled);
        terminal.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { "terminal:4242" }, spy.Calls);
    });

    [Fact]
    public void Menu_TerminalIsDisabled_WithoutAHostPid() => Sta((data, text) =>
    {
        var built = CardBandPresenter.Build(Model(Working("s1", @"C:\work\agentview")), Now, data, Ui(), text, new Spy());

        MenuItem terminal = CardOf(built.Element).ContextMenu!.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "terminal");
        Assert.False(terminal.IsEnabled);
    });

    [Fact]
    public void Menu_TuckRunsTheTuckAction_WithTheCharacterKey() => Sta((data, text) =>
    {
        var spy = new Spy();
        var built = CardBandPresenter.Build(Model(Working("s1", @"C:\work\agentview")), Now, data, Ui(), text, spy);

        MenuItem tuck = CardOf(built.Element).ContextMenu!.Items.OfType<MenuItem>().Single(i => (string)i.Tag == "tuck_away");
        tuck.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { "tuck:hatsune_miku" }, spy.Calls);
    });

    [Fact]
    public void TuckedKey_HidesTheCard_AndCountsInTheHud() => Sta((data, text) =>
    {
        BandUiState ui = Ui() with { Tucked = new HashSet<string> { "hatsune_miku" } };
        var built = CardBandPresenter.Build(Model(Working("s1", @"C:\work\agentview")), Now, data, ui, text, new Spy());

        Assert.Empty(built.Cards.Visible);
        Assert.Equal(1, built.Cards.Hud.TuckedCount);
    });
}
