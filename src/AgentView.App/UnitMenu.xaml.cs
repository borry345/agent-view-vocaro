using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AgentView.App.Dialogs;
using AgentView.Core.Types;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App;

/// <summary>
/// Right-click menu of a real character body (F13): six icons (snack, rename, favorite, pet, gift, cheer) and the affection
/// gauge (stage, bar to the next threshold, MAX). Each icon's enabled state and tooltip come from Engine.Preview when the
/// menu opens (UnitMenuModel, TA5-1); every action goes through Engine.Command.
/// </summary>
public partial class UnitMenu : Window
{
    private readonly App _host;
    private readonly BandModel _model;
    private readonly string _charId;
    private readonly string _name;
    private bool _closing;

    internal UnitMenu(App host, BodyPlacement body, BandModel model)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        ArgumentNullException.ThrowIfNull(body);
        _model = model ?? throw new ArgumentNullException(nameof(model));
        InitializeComponent();
        _charId = body.CharId ?? throw new ArgumentException("The null character has no menu.", nameof(body));
        UiText text = host.Text;
        CharacterView? view = model.Characters?.FirstOrDefault(c => c.CharId == _charId);
        _name = view?.DisplayName ?? _charId;
        NameText.Text = _name;
        if (view is not null)
        {
            StageText.Text = view.AffectionMax
                ? text.Get(UiKeys.MenuAffectionMax)
                : text.Format(UiKeys.MenuAffection, ("stage", view.Stage.ToString(CultureInfo.InvariantCulture)));
            AffectionBar.Value = AffectionGauge.Fraction(view, host.Data.Affection);
        }

        var buttons = new Dictionary<MenuAction, Button>
        {
            [MenuAction.Snack] = SnackButton,
            [MenuAction.Rename] = RenameButton,
            [MenuAction.Favorite] = FavoriteButton,
            [MenuAction.Pet] = PetButton,
            [MenuAction.Gift] = GiftButton,
            [MenuAction.Cheer] = CheerButton,
        };
        foreach (MenuEntry entry in UnitMenuModel.Build(body, model, host.Data, host.Preview, text))
        {
            Button button = buttons[entry.Action];
            button.IsEnabled = entry.State.Enabled;
            button.ToolTip = entry.State.Tooltip;
            ToolTipService.SetShowOnDisabled(button, true);
            if (entry.Command is Command command)
            {
                button.Click += (_, _) => Run(command);
            }
        }

        RenameButton.Click += (_, _) =>
        {
            _closing = true;
            Close();
            new RenameDialog(_host, _charId, _name).ShowDialog();
        };
        GiftButton.Click += (_, _) => OpenGiftList();
        Deactivated += (_, _) =>
        {
            if (!_closing && IsVisible && GiftButton.ContextMenu is not { IsOpen: true })
            {
                _closing = true;
                Close();
            }
        };
    }

    /// <summary>Shows the menu with its top-left at (x, y) in device-independent units.</summary>
    internal void ShowAt(double x, double y)
    {
        Left = x;
        Top = Math.Max(0, y - 120);
        Show();
        Activate();
    }

    private void Run(Command command)
    {
        TxResult result = _host.RunCommand(command);
        ResultText.Text = _host.ResultText(result);
    }

    private void OpenGiftList()
    {
        var menu = new ContextMenu { PlacementTarget = GiftButton };
        foreach (GiftOption option in UnitMenuModel.GiftOptions(_charId, _model, _host.Data, _host.Preview, _host.Text))
        {
            var entry = new MenuItem { Header = option.Label, IsEnabled = option.State.Enabled, ToolTip = option.State.Tooltip };
            ToolTipService.SetShowOnDisabled(entry, true);
            Command command = option.Command;
            entry.Click += (_, _) => Run(command);
            menu.Items.Add(entry);
        }

        if (menu.Items.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = _host.Text.Get(UiKeys.MenuGiftNone), IsEnabled = false });
        }

        GiftButton.ContextMenu = menu;
        menu.IsOpen = true;
    }
}
