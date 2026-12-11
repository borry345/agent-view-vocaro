using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.Data;

namespace AgentView.App.Cards;

internal enum ShopTab
{
    Recruit,
    Dorm,
    Snack,
    Furniture,
}

/// <summary>
/// Shop window content (F5, F6, F7): recruit, dorm upgrade, snacks and furniture. Whether an action is possible comes from
/// Engine.Preview (TA5-1); clicks send Engine.Command and the result line shows what happened.
/// </summary>
internal sealed class ShopContent
{
    private const string PickRequiredKey = "recruit.pick_required";

    private static readonly ControlTemplate Flat = (ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
        "<Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
        "BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='6' Padding='{TemplateBinding Padding}'>" +
        "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");

    private readonly GameData _data;
    private readonly UiText _text;
    private readonly Func<Command, TxResult> _preview;
    private readonly Func<Command, TxResult> _run;
    private readonly Func<TxResult, string> _resultText;

    private readonly TextBlock _balance = Label(string.Empty, CardBandStyle.Call, bold: true);
    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal };
    private readonly StackPanel _body = new() { Margin = new Thickness(14) };
    private readonly TextBlock _result = Label(string.Empty, CardBandStyle.Dim);

    private BandModel? _model;
    private ShopTab _tab = ShopTab.Recruit;
    private string? _picked;
    private string? _signature;

    internal ShopContent(GameData data, UiText text, Func<Command, TxResult> preview, Func<Command, TxResult> run,
                         Func<TxResult, string> resultText)
    {
        _data = data;
        _text = text;
        _preview = preview;
        _run = run;
        _resultText = resultText;

        var head = new DockPanel { Margin = new Thickness(14, 10, 14, 0) };
        DockPanel.SetDock(_balance, Dock.Right);
        _balance.Margin = new Thickness(0, 0, 0, 8);
        head.Children.Add(_balance);
        head.Children.Add(_tabs);

        _result.Margin = new Thickness(14, 0, 14, 8);

        var root = new DockPanel { Background = CardBandStyle.Window };
        var top = new Border { BorderBrush = CardBandStyle.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = head };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(_result, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(_result);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _body });
        Root = root;
    }

    internal FrameworkElement Root { get; }

    internal void Select(ShopTab tab)
    {
        _tab = Shown(tab) ? tab : ShopTab.Recruit;
        Rebuild();
    }

    // Furniture has nowhere to go and the dorm sets no limit until the dorm window exists, so both tabs are off by data.
    private bool Shown(ShopTab tab) =>
        (tab != ShopTab.Furniture || _data.Ui.ShopFurnitureTab) && (tab != ShopTab.Dorm || _data.Ui.ShopDormTab);

    /// <summary>Called on the 1 s refresh; rebuilds only when something the shop shows has changed.</summary>
    internal void Update(BandModel model)
    {
        string signature = model.Balance + "|" + model.DormGrade + "|" + model.UpgradeToGrade
                           + "|" + string.Join(",", model.Roster.Select(r => r.CharId))
                           + "|" + string.Join(",", model.RecruitCandidates ?? Array.Empty<string>())
                           + "|" + string.Join(",", (model.Furniture ?? Array.Empty<FurnitureView>()).Select(f => f.DefId))
                           + "|" + string.Join(",", (model.Items ?? new Dictionary<string, long>()).Select(p => p.Key + "=" + p.Value));
        _model = model;
        if (signature != _signature)
        {
            _signature = signature;
            Rebuild();
        }
    }

    private void Rebuild()
    {
        if (_model is not BandModel model)
        {
            return;
        }

        _balance.Text = Money(model.Balance);
        _tabs.Children.Clear();
        foreach ((ShopTab tab, string key) in new[]
                 {
                     (ShopTab.Recruit, UiKeys.ShopTabRecruit), (ShopTab.Dorm, UiKeys.ShopTabDorm),
                     (ShopTab.Snack, UiKeys.ShopTabItems), (ShopTab.Furniture, UiKeys.ShopTabFurniture),
                 })
        {
            if (!Shown(tab))
            {
                continue;
            }

            bool on = tab == _tab;
            Button button = Button(_text.Get(key), "tab:" + tab, on ? CardBandStyle.Chip : Brushes.Transparent,
                                   on ? CardBandStyle.Text : CardBandStyle.Dim);
            button.Margin = new Thickness(0, 0, 4, 8);
            button.Click += (_, _) =>
            {
                _result.Text = string.Empty;
                Select(tab);
            };
            _tabs.Children.Add(button);
        }

        _body.Children.Clear();
        switch (_tab)
        {
            case ShopTab.Recruit:
                BuildRecruit(model);
                break;
            case ShopTab.Dorm:
                BuildDorm(model);
                break;
            case ShopTab.Snack:
                foreach (ItemDef item in _data.Items.Items)
                {
                    long stock = model.Items is not null && model.Items.TryGetValue(item.Id, out long n) ? n : 0;
                    BuyRow(item.NameKey, item.Price, stock, new Command(CommandKinds.BuyItem, TargetId: item.Id, Quantity: 1), item.Id);
                }

                break;
            default:
                foreach (FurnitureDef def in _data.Furniture.Furniture)
                {
                    long owned = (model.Furniture ?? Array.Empty<FurnitureView>()).Count(f => f.DefId == def.Id);
                    BuyRow(def.NameKey, def.Price, owned, new Command(CommandKinds.BuyFurniture, TargetId: def.Id), def.Id);
                }

                break;
        }
    }

    private void BuildRecruit(BandModel model)
    {
        int roster = model.Roster.Count(r => !r.IsOrphan);
        int cap = BandScene.GradeOf(_data, model.DormGrade).CharCap;
        long cost = RecruitCost(roster + 1);
        bool full = _data.Ui.ShopDormTab && roster >= cap;

        string count = _data.Ui.ShopDormTab
            ? _text.Format("ui.shop.roster", ("count", Number(roster)), ("cap", Number(cap)), ("grade", Number(model.DormGrade)))
            : _text.Format("ui.shop.roster_open", ("count", Number(roster)));
        string price = _text.Format(full ? "ui.shop.next_cost" : "ui.shop.this_cost",
                                    ("cost", cost == 0 ? _text.Get("ui.shop.free") : Money(cost)));
        _body.Children.Add(Split(Label(count, CardBandStyle.Dim), Label(price, CardBandStyle.Dim), 12));

        if (full)
        {
            Button toDorm = Button(_text.Get("ui.shop.to_dorm"), "to_dorm", CardBandStyle.Call, CardBandStyle.Panel);
            toDorm.Click += (_, _) => Select(ShopTab.Dorm);
            _body.Children.Add(Box(Split(TwoLines(_text.Get("ui.shop.full"), _text.Get("ui.shop.full_hint")), toDorm, 0)));
            return;
        }

        IReadOnlyList<string> candidates = model.RecruitCandidates ?? Array.Empty<string>();
        if (candidates.Count == 0)
        {
            _body.Children.Add(Box(Label(_text.Get("recruit.no_candidates"), CardBandStyle.Text)));
            return;
        }

        bool pick = roster + 1 <= _data.Economy.Recruit.PickUntilRosterSize;
        if (!pick || (_picked is not null && !candidates.Contains(_picked)))
        {
            _picked = null;
        }

        var grid = new UniformGrid { Columns = 5 };
        foreach (string id in candidates)
        {
            grid.Children.Add(CandidateCard(id, pick));
        }

        _body.Children.Add(grid);

        Command command = pick ? new Command(CommandKinds.Recruit, TargetId: _picked) : new Command(CommandKinds.Recruit);
        string label = !pick ? _text.Get("ui.shop.recruit_random")
            : _picked is null ? _text.Get(PickRequiredKey)
            : _text.Format("ui.shop.recruit_named", ("name", CharName(_picked)));
        Button confirm = Action(command, label, "confirm", enabled: !pick || _picked is not null);
        DockPanel foot = Split(Label(_text.Get("ui.shop.recruit_note"), CardBandStyle.Dim), confirm, 0);
        foot.Margin = new Thickness(0, 14, 0, 0);
        _body.Children.Add(foot);
    }

    private Button CandidateCard(string id, bool pick)
    {
        string name = CharName(id);
        CharacterDef? def = _data.Characters.Characters.FirstOrDefault(c => c.Id == id);
        Brush? image = PortraitImages.Real(AppContext.BaseDirectory, id, def?.DefaultSkin ?? "default", false);

        var face = new Grid { Width = 70, Height = 70, Margin = new Thickness(0, 0, 0, 6) };
        face.Children.Add(new Ellipse { Fill = image ?? CardBandRenderer.PortraitFill(id) });
        if (image is null)
        {
            TextBlock initial = Label(name.Length > 0 ? name[..1] : "?", CardBandStyle.Panel, bold: true);
            initial.FontSize = 24;
            initial.HorizontalAlignment = HorizontalAlignment.Center;
            initial.VerticalAlignment = VerticalAlignment.Center;
            face.Children.Add(initial);
        }

        var stack = new StackPanel();
        stack.Children.Add(face);
        TextBlock caption = Label(name, CardBandStyle.Text);
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(caption);

        Button card = Button(stack, "candidate:" + id, CardBandStyle.Panel, CardBandStyle.Text);
        card.Padding = new Thickness(4, 10, 4, 8);
        card.Margin = new Thickness(0, 0, 8, 8);
        card.BorderBrush = id == _picked ? CardBandStyle.Call : CardBandStyle.Line;
        card.BorderThickness = new Thickness(id == _picked ? 2 : 1);
        card.IsEnabled = pick;
        card.Click += (_, _) =>
        {
            _picked = id;
            Rebuild();
        };
        return card;
    }

    private void BuildDorm(BandModel model)
    {
        DormGrade now = BandScene.GradeOf(_data, model.DormGrade);
        _body.Children.Add(Box(TwoLines(_text.Format(UiKeys.ShopDormGrade, ("grade", Number(model.DormGrade))),
                                        _text.Format("ui.shop.dorm_cap", ("cap", Number(now.CharCap))))));

        if (model.UpgradeToGrade is int target)
        {
            _body.Children.Add(Box(Label(_text.Format(UiKeys.ShopDormInProgress, ("grade", Number(target))), CardBandStyle.Text)));
            return;
        }

        DormGrade? next = _data.Dorm.Grades.FirstOrDefault(g => g.Grade == model.DormGrade + 1);
        if (next?.UpgradeCost is not long cost)
        {
            _body.Children.Add(Box(Label(_text.Get("dorm.max_grade"), CardBandStyle.Text)));
            return;
        }

        string detail = _text.Format("ui.shop.dorm_next",
                                     ("cap", Number(next.CharCap)), ("cost", Money(cost)), ("time", Duration(next.UpgradeDurationMin ?? 0)));
        var command = new Command(CommandKinds.StartUpgrade);
        string label = cost > model.Balance
            ? _text.Format("ui.shop.short", ("amount", Money(cost - model.Balance)))
            : _text.Get("ui.shop.upgrade");
        Button upgrade = Action(command, label, "upgrade");
        string title = _text.Format("ui.shop.dorm_next_title", ("grade", Number(next.Grade)));
        _body.Children.Add(Box(Split(TwoLines(title, detail), upgrade, 0)));
    }

    private void BuyRow(string nameKey, long price, long owned, Command command, string id)
    {
        string detail = Money(price) + " · " + _text.Format(UiKeys.ShopStock, ("count", owned.ToString(CultureInfo.InvariantCulture)));
        Button buy = Action(command, _text.Get(UiKeys.ShopBuy), "buy:" + id);
        _body.Children.Add(Box(Split(TwoLines(_text.Get(nameKey), detail), buy, 0)));
    }

    /// <summary>The primary action button: Preview decides enabled and the refusal tooltip; the click runs the command.</summary>
    private Button Action(Command command, string label, string uid, bool enabled = true)
    {
        TxResult preview = enabled ? _preview(command) : new TxResult(false, PickRequiredKey, 0);
        Button button = Button(label, uid, preview.Ok ? CardBandStyle.Call : CardBandStyle.Chip,
                               preview.Ok ? CardBandStyle.Panel : CardBandStyle.Dim);
        button.IsEnabled = preview.Ok;
        button.FontWeight = FontWeights.Bold;
        button.Padding = new Thickness(20, 7, 20, 7);
        if (!preview.Ok)
        {
            button.ToolTip = _text.Get(preview.ReasonKey ?? ActionStates.UnknownReasonKey);
            ToolTipService.SetShowOnDisabled(button, true);
        }

        button.Click += (_, _) =>
        {
            _result.Text = _resultText(_run(command));
            _signature = null;
        };
        return button;
    }

    private long RecruitCost(int n)
    {
        IReadOnlyList<CostBand> bands = _data.Economy.Recruit.CostBands;
        CostBand? band = bands.FirstOrDefault(b => n >= b.MinN && n <= b.MaxN) ?? bands.LastOrDefault();
        return band?.Cost ?? 0;
    }

    private string CharName(string id)
    {
        CharacterDef? def = _data.Characters.Characters.FirstOrDefault(c => c.Id == id);
        return def is null ? id : _text.Get(def.NameKey);
    }

    private string Duration(int minutes) => minutes % 60 == 0 && minutes > 0
        ? _text.Format("ui.shop.hours", ("count", Number(minutes / 60)))
        : _text.Format("ui.shop.minutes", ("count", Number(minutes)));

    private string Money(long amount) => _text.Format("ui.shop.money", ("amount", amount.ToString("N0", CultureInfo.InvariantCulture)));

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static TextBlock Label(string text, Brush color, bool bold = false) => new()
    {
        Text = text,
        Foreground = color,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
    };

    private static Button Button(object content, string uid, Brush background, Brush foreground) => new()
    {
        Content = content,
        Uid = uid,
        Template = Flat,
        Background = background,
        Foreground = foreground,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(14, 6, 14, 6),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static DockPanel Split(UIElement left, FrameworkElement right, double bottom)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, bottom) };
        DockPanel.SetDock(right, Dock.Right);
        right.Margin = new Thickness(10, 0, 0, 0);
        row.Children.Add(right);
        row.Children.Add(left);
        return row;
    }

    private static StackPanel TwoLines(string title, string detail)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(Label(title, CardBandStyle.Text, bold: true));
        stack.Children.Add(Label(detail, CardBandStyle.Dim));
        return stack;
    }

    private static Border Box(UIElement child) => new()
    {
        Background = CardBandStyle.Panel,
        BorderBrush = CardBandStyle.Line,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(12, 10, 12, 10),
        Margin = new Thickness(0, 0, 0, 8),
        Child = child,
    };
}
