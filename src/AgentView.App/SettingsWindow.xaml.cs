using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AgentView.Core.Types;
using AgentView.Installer;

namespace AgentView.App;

/// <summary>
/// Settings (F13, F16, F18, F20): sort key (ui.json list), overlay, scale (ui.json scales), auto start (registry value read
/// when the window opens), hook status with uninstall/reinstall, and the about tab (credits, data override location, user
/// data issues, the remove-hooks-before-deleting notice).
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly App _host;
    private bool _loading;

    internal SettingsWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        UiText text = host.Text;
        Title = text.Get(UiKeys.SettingsTitle);
        GeneralTab.Header = text.Get(UiKeys.SettingsTabGeneral);
        HooksTab.Header = text.Get(UiKeys.SettingsTabHooks);
        AboutTab.Header = text.Get(UiKeys.SettingsTabAbout);
        SortLabel.Text = text.Get(UiKeys.SettingsSort);
        OverlayBox.Content = text.Get(UiKeys.SettingsOverlay);
        ScaleLabel.Text = text.Get(UiKeys.SettingsScale);
        AutostartBox.Content = text.Get(UiKeys.SettingsAutostart);
        UninstallButton.Content = text.Get(UiKeys.SettingsUninstall);
        ReinstallButton.Content = text.Get(UiKeys.SettingsReinstall);
        UninstallNotice.Text = text.Get(UiKeys.SettingsUninstallNotice);
        AboutUninstallNotice.Text = text.Get(UiKeys.SettingsUninstallNotice);
        DataOverrideNotice.Text = text.Get(UiKeys.SettingsDataOverrideNotice);
        DataIssuesTitle.Text = text.Get(UiKeys.SettingsDataIssues);
        CreditsView.Fill(CreditsPanel, host.Data.Credits);
        FillDataIssues();
        LoadValues();
        SetHookStatus(host.LastHookStatus);

        SortBox.SelectionChanged += (_, _) => Change(s => s.SortKey = (string)((ComboBoxItem)SortBox.SelectedItem).Tag);
        OverlayBox.Click += (_, _) => Change(s => s.Overlay = OverlayBox.IsChecked == true);
        ScaleBox.SelectionChanged += (_, _) => Change(s => s.Scale = (int)((ComboBoxItem)ScaleBox.SelectedItem).Tag);
        AutostartBox.Click += (_, _) =>
        {
            bool wanted = AutostartBox.IsChecked == true;
            if (AutoStart.Disabled)
            {
                Change(s => s.Autostart = wanted);
                return;
            }

            AutoStart.SetEnabled(wanted);
            bool actual = AutoStart.IsEnabled();
            Change(s => s.Autostart = actual);
            _loading = true;
            AutostartBox.IsChecked = actual;
            _loading = false;
        };
        UninstallButton.Click += (_, _) =>
        {
            InstallResult result = _host.UninstallHooks();
            HookResultText.Text = result.Ok ? _host.Text.Get(UiKeys.CommonDone) : _host.Text.Get(result.ReasonKey ?? "install.write_failed");
        };
        ReinstallButton.Click += (_, _) =>
        {
            (InstallResult result, HookStatus status) = _host.InstallHooks();
            HookResultText.Text = result.Ok ? _host.StatusText(status) : _host.Text.Get(result.ReasonKey ?? "install.write_failed");
        };
    }

    /// <summary>Selects tab (0 general, 1 hooks, 2 about).</summary>
    internal void SelectTab(int index) => Tabs.SelectedIndex = Math.Clamp(index, 0, Tabs.Items.Count - 1);

    /// <summary>Shows the hook status line.</summary>
    internal void SetHookStatus(HookStatus status)
    {
        HookStatusText.Text = _host.Text.Format(UiKeys.SettingsHookStatus, ("status", _host.StatusText(status)));
    }

    private void LoadValues()
    {
        _loading = true;
        SaveSettings settings = _host.Settings;
        UiConfig ui = _host.Data.Ui;
        foreach (SortKeyDef key in ui.SortKeys)
        {
            var item = new ComboBoxItem { Content = _host.Text.Get(key.LabelKey), Tag = key.Id };
            SortBox.Items.Add(item);
            if (key.Id == settings.SortKey)
            {
                SortBox.SelectedItem = item;
            }
        }

        foreach (int scale in ui.Scales)
        {
            var item = new ComboBoxItem
            {
                Content = _host.Text.Format(UiKeys.SettingsScaleItem, ("scale", scale.ToString(CultureInfo.InvariantCulture))),
                Tag = scale,
            };
            ScaleBox.Items.Add(item);
            if (scale == settings.Scale)
            {
                ScaleBox.SelectedItem = item;
            }
        }

        OverlayBox.IsChecked = settings.Overlay;

        // F18: the checkbox shows the real registry value read now (falls back to the saved flag when access is disabled).
        AutostartBox.IsChecked = AutoStart.Disabled ? settings.Autostart : AutoStart.IsEnabled();
        _loading = false;
    }

    private void FillDataIssues()
    {
        DataIssuesPanel.Children.Clear();
        if (_host.DataIssues.Count == 0)
        {
            DataIssuesPanel.Children.Add(new TextBlock { Text = _host.Text.Get(UiKeys.SettingsNoDataIssues), TextWrapping = TextWrapping.Wrap });
            return;
        }

        foreach (string line in _host.DataIssues.Select(_host.IssueText))
        {
            DataIssuesPanel.Children.Add(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap });
        }
    }

    private void Change(Action<SaveSettings> change)
    {
        if (_loading)
        {
            return;
        }

        _host.ChangeSettings(change);
    }
}
