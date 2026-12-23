using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using AgentView.App.Cards;
using AgentView.Core.Control;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;
using MenuItem = System.Windows.Controls.MenuItem;
using Rect = AgentView.Core.Types.Rect;

namespace AgentView.App.Tests;

/// <summary>F22: the dark right-click menu and the content and place of the response window.</summary>
public sealed class ReplyAndMenuTests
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

    private static BandModel Model(SessionView session, IReadOnlyDictionary<string, AskContent>? asks = null) =>
        new(1240, 1, 0, new[] { new RosterEntry("hatsune_miku", 1, 0, "default", null, false) }, new[] { session },
            new List<Assignment> { new(session.Sid, "hatsune_miku", 0, 1, null) }, new List<string>(), "favorite_affection", null, null,
            AskContents: asks);

    private static SessionView Session(UnitState state, params UnitStateView[] subs)
    {
        var units = new List<UnitStateView> { new("0123456789abcdef", null, 1, state, 0, null, 0, "Bash", false, "Bash") };
        units.AddRange(subs);
        return new SessionView("0123456789abcdef", @"C:\work\agentview", state, 0, units, false, state, 4242, false, false, null, null);
    }

    private static UnitStateView Sub(string aid, UnitState state, string? type) =>
        new("0123456789abcdef", aid, 2, state, 0, null, 0, "Edit", false, "Edit", type);

    private static BandUiState Ui(params string[] expanded) =>
        new(BarScope.SessionsOnly, LabelSource.Folder, new HashSet<string>(), new HashSet<string>(expanded), double.PositiveInfinity, false, 0);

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

    private static CardBandPresenter.Built Build(BandModel model, GameData data, UiText text, Spy spy, params string[] expanded) =>
        CardBandPresenter.Build(model, Now, data, Ui(expanded), text, spy);

    private static ResponseView View(BandModel model, GameData data, UiText text, string? aid) =>
        ReplyContent.For(Build(model, data, text, new Spy()).Cards.Visible.Single(), aid, model, text, Now);

    [Fact]
    public void MenuHeader_ShowsTheSessionLabelAndState_AndCannotBePicked() => Sta((data, text) =>
    {
        var built = Build(Model(Session(UnitState.Permission)), data, text, new Spy());

        ContextMenu menu = Walk(built.Element).First(e => e.Uid == "card").ContextMenu!;
        MenuItem header = menu.Items.OfType<MenuItem>().First();
        Assert.Equal("agentview · 허락해 주세요", header.Header);
        Assert.False(header.IsEnabled);
    });

    [Fact]
    public void Menu_IsDrawnDark_LikeTheMockup() => Sta((data, text) =>
    {
        var built = Build(Model(Session(UnitState.Working)), data, text, new Spy());

        ContextMenu menu = Walk(built.Element).First(e => e.Uid == "card").ContextMenu!;
        Assert.Same(DarkMenu.MenuStyle, menu.Style);
        Assert.All(menu.Items.OfType<MenuItem>(), i => Assert.NotNull(i.Style));
        Assert.All(menu.Items.OfType<Separator>(), s => Assert.NotNull(s.Style));
    });

    [Fact]
    public void TreeRow_RightClickOpensTheTerminal_AndLeftClickRepliesOnlyWhenThatRowCalls() => Sta((data, text) =>
    {
        var spy = new Spy();
        var model = Model(Session(UnitState.Asking, Sub("a1", UnitState.Asking, "Explore"), Sub("a2", UnitState.Working, "Plan")));
        var built = Build(model, data, text, spy, "0123456789abcdef");
        List<FrameworkElement> rows = Walk(built.Element).Where(e => e.Uid == "subagent_row").ToList();
        FrameworkElement calling = rows.Single(r => ((SubagentRow)r.Tag).Aid == "a1");
        FrameworkElement working = rows.Single(r => ((SubagentRow)r.Tag).Aid == "a2");

        Click(working, UIElement.MouseRightButtonUpEvent, System.Windows.Input.MouseButton.Right);
        Click(working, UIElement.MouseLeftButtonUpEvent, System.Windows.Input.MouseButton.Left);
        Click(calling, UIElement.MouseLeftButtonUpEvent, System.Windows.Input.MouseButton.Left);

        Assert.Equal(new[] { "terminal:4242", "reply:0123456789abcdef:a1" }, spy.Calls);
    });

    private static void Click(UIElement target, RoutedEvent routed, System.Windows.Input.MouseButton button) =>
        target.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, button) { RoutedEvent = routed });

    [Fact]
    public void Reply_ForASubagentRequest_IsLive_AndNamesTheRequester() => Sta((data, text) =>
    {
        var model = Model(Session(UnitState.Working, Sub("a1", UnitState.Permission, "Explore")));

        ResponseView v = View(model, data, text, "a1");

        Assert.Equal(ResponseState.Live, v.State);
        Assert.Equal("Explore", v.Requester);
        Assert.Equal("permission", v.Kind);
        Assert.Equal("Edit", v.Tool);
    });

    [Fact]
    public void Reply_CarriesTheCharacterNameAndTheQuestionOfTheUnit() => Sta((data, text) =>
    {
        var asks = new Dictionary<string, AskContent>
        {
            ["0123456789abcdef|"] = new("0123456789abcdef", null, "t1", new[] { new AskQuestion("어느 폴더부터?", new[] { "src", "tests" }) }),
        };
        var model = Model(Session(UnitState.Asking), asks) with
        {
            Characters = new[] { new CharacterView("hatsune_miku", "미쿠", "default", 0, default, 0, 0, false, 0) },
        };

        ResponseView v = View(model, data, text, null);

        Assert.Equal("미쿠", v.Name);
        Assert.Equal("어느 폴더부터?", v.Question);
        Assert.Equal(new[] { "src", "tests" }, v.Options);
    });

    [Fact]
    public void ReplyWindow_HeaderShowsRequesterLabelFolderTimeAndShortSid() => Sta((data, text) =>
    {
        var model = Model(Session(UnitState.Permission));
        var window = new ResponseWindow(text, 4242, _ => { });

        window.Apply(View(model, data, text, null), "agentview");

        string shown = string.Join("|", Walk((DependencyObject)window.Content).OfType<TextBlock>().Select(t => t.Text));
        Assert.Contains("요청자: 메인 · agentview", shown, StringComparison.Ordinal);
        Assert.Contains("agentview · 10분째 · 01234567", shown, StringComparison.Ordinal);
        Assert.Contains("허락 요청: Bash", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("89abcdef", shown, StringComparison.Ordinal);
        // A normal window, not a popup: title bar, taskbar entry, stays open when focus moves away.
        Assert.Equal(WindowStyle.SingleBorderWindow, window.WindowStyle);
        Assert.True(window.ShowInTaskbar);
        Assert.False(window.Topmost);
        Assert.Equal("agentview — agentview", window.Title);
    });

    [Fact]
    public void ReplyWindow_PermissionShowsWhatIsAskedFor_WithoutAllowOrDeny() => Sta((data, text) =>
    {
        var model = Model(Session(UnitState.Permission));
        SessionCard card = Build(model, data, text, new Spy()).Cards.Visible.Single();
        var asks = new AskSummaries();
        asks.Put(new AskSummary(card.Sid!, null, "Bash", long.MaxValue, "git push origin main"));

        ResponseView v = ReplyContent.For(card, null, model, text, Now, asks);
        var window = new ResponseWindow(text, 4242, _ => { });
        window.Apply(v, "agentview");

        string shown = string.Join("|", Walk((DependencyObject)window.Content).OfType<TextBlock>().Select(t => t.Text));
        Assert.Contains("허락 요청: Bash\ngit push origin main", shown, StringComparison.Ordinal);
        Assert.Equal(new[] { "terminal" }, v.Buttons.Select(b => b.Id));
    });

    [Fact]
    public void ReplyWindow_ShowsTheQuestionTheHookSent_BeforeTheTranscriptHasIt() => Sta((data, text) =>
    {
        var model = Model(Session(UnitState.Asking));
        SessionCard card = Build(model, data, text, new Spy()).Cards.Visible.Single();
        var asks = new AskSummaries();
        asks.Put(new AskSummary(card.Sid!, null, "AskUserQuestion", long.MaxValue, null,
            new[] { new AskQuestion("어느 폴더부터?", new[] { "src", "tests" }) }));

        ResponseView v = ReplyContent.For(card, null, model, text, Now, asks);

        Assert.Equal("어느 폴더부터?", v.Question);
        Assert.Equal(new[] { "src", "tests" }, v.Options);
    });

    [Theory]
    [InlineData(1800, 500, 1492, 500)]
    [InlineData(1800, 1000, 1492, 840)]
    [InlineData(100, -50, 0, 0)]
    public void ReplyWindow_OpensLeftOfTheCard_InsideTheWorkArea(double cardX, double cardY, double x, double y)
    {
        Rect r = ReplyPlacement.Place(new Rect(cardX, cardY, 70, 90), 300, 200, new Rect(0, 0, 1920, 1040), 8);

        Assert.Equal(x, r.X);
        Assert.Equal(y, r.Y);
    }
}
