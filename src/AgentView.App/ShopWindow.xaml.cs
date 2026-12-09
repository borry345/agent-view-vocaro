using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AgentView.Core.Game;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>
/// Shop (F5, F6, F7): furniture and snack purchase, storage with placement, dorm upgrade and recruiting. Every button's
/// enabled state and tooltip come from Engine.Preview (TA5-1) when the lists are (re)built; clicks send Engine.Command and
/// refusals show the ReasonKey text. Recruit candidates come from BandModel.RecruitCandidates.
/// </summary>
public partial class ShopWindow : Window
{
    private readonly App _host;
    private string? _signature;

    internal ShopWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        UiText text = host.Text;
        Title = text.Get(UiKeys.ShopTitle);
        FurnitureTab.Header = text.Get(UiKeys.ShopTabFurniture);
        ItemsTab.Header = text.Get(UiKeys.ShopTabItems);
        StorageTab.Header = text.Get(UiKeys.ShopTabStorage);
        DormTab.Header = text.Get(UiKeys.ShopTabDorm);
        RecruitTab.Header = text.Get(UiKeys.ShopTabRecruit);
        Refresh();
    }

    /// <summary>Selects tab (0 furniture, 1 snacks, 2 storage, 3 dorm, 4 recruit).</summary>
    internal void SelectTab(int index) => Tabs.SelectedIndex = Math.Clamp(index, 0, Tabs.Items.Count - 1);

    /// <summary>
    /// Called on the 1 s refresh: updates the balance and rebuilds the lists (with fresh previews) when anything that can change
    /// a preview changed (balance, grade, upgrade, roster, candidates, furniture, items).
    /// </summary>
    internal void Refresh()
    {
        BandModel? model = _host.Snapshot();
        if (model is null)
        {
            return;
        }

        BalanceText.Text = Money(model.Balance);
        string signature = model.Balance + "|" + model.DormGrade + "|" + model.UpgradeToGrade
                           + "|" + string.Join(",", model.Roster.Select(r => r.CharId))
                           + "|" + string.Join(",", model.RecruitCandidates ?? Array.Empty<string>())
                           + "|" + string.Join(",", (model.Furniture ?? Array.Empty<FurnitureView>()).Select(f => f.ToString()))
                           + "|" + string.Join(",", (model.Items ?? new System.Collections.Generic.Dictionary<string, long>()).Select(p => p.Key + "=" + p.Value));
        if (signature == _signature)
        {
            return;
        }

        _signature = signature;
        BuildFurniture();
        BuildItems(model);
        BuildStorage(model);
        BuildDorm(model);
        BuildRecruit(model);
    }

    private string Money(long amount) =>
        _host.Text.Format("currency.format", ("amount", amount.ToString("N0", CultureInfo.InvariantCulture)));

    private void Run(Command command)
    {
        TxResult result = _host.RunCommand(command);
        ResultText.Text = result.Ok && result.Cost > 0 ? _host.ResultText(result) + " (" + Money(result.Cost) + ")" : _host.ResultText(result);
        Refresh();
    }

    private Button ActionButton(Command command, string labelKey, double minWidth = 80)
    {
        var button = new Button { Content = _host.Text.Get(labelKey), MinWidth = minWidth };
        Apply(button, ActionStates.From(_host.Preview(command), _host.Text, labelKey));
        button.Click += (_, _) => Run(command);
        return button;
    }

    private static void Apply(Button button, ActionState state)
    {
        button.IsEnabled = state.Enabled;
        button.ToolTip = state.Tooltip;
        ToolTipService.SetShowOnDisabled(button, true);
    }

    private void BuildFurniture()
    {
        FurniturePanel.Children.Clear();
        foreach (FurnitureDef def in _host.Data.Furniture.Furniture)
        {
            FurniturePanel.Children.Add(Row(_host.Text.Get(def.NameKey) + "  " + Money(def.Price),
                                            ActionButton(new Command(CommandKinds.BuyFurniture, TargetId: def.Id), UiKeys.ShopBuy)));
        }
    }

    private void BuildItems(BandModel model)
    {
        ItemsPanel.Children.Clear();
        foreach (ItemDef item in _host.Data.Items.Items)
        {
            long stock = model.Items is not null && model.Items.TryGetValue(item.Id, out long n) ? n : 0;
            string label = _host.Text.Get(item.NameKey) + "  " + Money(item.Price) + "  "
                           + _host.Text.Format(UiKeys.ShopStock, ("count", stock.ToString(CultureInfo.InvariantCulture)));
            ItemsPanel.Children.Add(Row(label, ActionButton(new Command(CommandKinds.BuyItem, TargetId: item.Id, Quantity: 1), UiKeys.ShopBuy)));
        }
    }

    private void BuildStorage(BandModel model)
    {
        StoragePanel.Children.Clear();
        DormGrade grade = BandScene.GradeOf(_host.Data, model.DormGrade);
        foreach (FurnitureView f in model.Furniture ?? Array.Empty<FurnitureView>())
        {
            FurnitureDef? def = _host.Data.Furniture.Furniture.FirstOrDefault(d => d.Id == f.DefId);
            if (def is null)
            {
                continue;
            }

            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            string where = f.Placed is null ? _host.Text.Get(UiKeys.ShopInStorage) : SlotText(f.Placed);
            row.Children.Add(new TextBlock { Text = _host.Text.Get(def.NameKey) + "  (" + where + ")", Width = 220, VerticalAlignment = VerticalAlignment.Center });
            var slots = new ComboBox { Width = 110, Margin = new Thickness(0, 0, 6, 0) };
            bool wall = def.Slot == "wall";
            int count = wall ? grade.WallSlots : grade.FloorSlots;
            for (int i = 0; i < count; i++)
            {
                var slot = new SlotRef(wall ? "wall" : "floor", i);
                slots.Items.Add(new ComboBoxItem { Content = SlotText(slot), Tag = slot });
            }

            string iid = f.Iid;
            var place = new Button { Content = _host.Text.Get(UiKeys.ShopPlace), MinWidth = 60, Margin = new Thickness(0, 0, 6, 0) };
            void PreviewPlace()
            {
                Apply(place, slots.SelectedItem is ComboBoxItem { Tag: SlotRef target }
                    ? ActionStates.From(_host.Preview(new Command(CommandKinds.Place, TargetId: iid, Slot: target)), _host.Text, UiKeys.ShopPlace)
                    : new ActionState(false, _host.Text.Get("place.slot_mismatch")));
            }

            slots.SelectionChanged += (_, _) => PreviewPlace();
            if (slots.Items.Count > 0)
            {
                slots.SelectedIndex = 0;
            }

            PreviewPlace();
            place.Click += (_, _) =>
            {
                if (slots.SelectedItem is ComboBoxItem { Tag: SlotRef target })
                {
                    Run(new Command(CommandKinds.Place, TargetId: iid, Slot: target));
                }
            };
            Button unplace = ActionButton(new Command(CommandKinds.Unplace, TargetId: iid), UiKeys.ShopUnplace, 60);
            row.Children.Add(slots);
            row.Children.Add(place);
            row.Children.Add(unplace);
            StoragePanel.Children.Add(row);
        }
    }

    private void BuildDorm(BandModel model)
    {
        DormPanel.Children.Clear();
        UiText text = _host.Text;
        DormPanel.Children.Add(new TextBlock
        {
            Text = text.Format(UiKeys.ShopDormGrade, ("grade", model.DormGrade.ToString(CultureInfo.InvariantCulture))),
            Margin = new Thickness(0, 0, 0, 8),
        });
        if (model.UpgradeToGrade is int target)
        {
            DormPanel.Children.Add(new TextBlock { Text = text.Format(UiKeys.ShopDormInProgress, ("grade", target.ToString(CultureInfo.InvariantCulture))) });
            return;
        }

        var upgrade = new Command(CommandKinds.StartUpgrade);
        TxResult preview = _host.Preview(upgrade);
        string label = text.Format(UiKeys.ShopDormUpgrade, ("grade", (model.DormGrade + 1).ToString(CultureInfo.InvariantCulture)))
                       + (preview.Ok && preview.Cost > 0 ? "  " + Money(preview.Cost) : string.Empty);
        DormPanel.Children.Add(Row(label, ActionButton(upgrade, UiKeys.ShopBuy)));
    }

    private void BuildRecruit(BandModel model)
    {
        RecruitPanel.Children.Clear();
        UiText text = _host.Text;
        Button recruitAny = ActionButton(new Command(CommandKinds.Recruit), UiKeys.ShopRecruit, 120);
        recruitAny.HorizontalAlignment = HorizontalAlignment.Left;
        recruitAny.Margin = new Thickness(0, 0, 0, 10);
        RecruitPanel.Children.Add(recruitAny);
        foreach (string id in model.RecruitCandidates ?? Array.Empty<string>())
        {
            CharacterDef? def = _host.Data.Characters.Characters.FirstOrDefault(c => c.Id == id);
            RecruitPanel.Children.Add(Row(def is null ? id : text.Get(def.NameKey),
                                          ActionButton(new Command(CommandKinds.Recruit, TargetId: id), UiKeys.ShopRecruitPick)));
        }
    }

    private string SlotText(SlotRef slot) => _host.Text.Format(slot.SlotType == "wall" ? UiKeys.ShopSlotWall : UiKeys.ShopSlotFloor,
                                                                 ("index", (slot.Index + 1).ToString(CultureInfo.InvariantCulture)));

    private static StackPanel Row(string label, Button button)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        row.Children.Add(new TextBlock { Text = label, Width = 320, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        row.Children.Add(button);
        return row;
    }
}
