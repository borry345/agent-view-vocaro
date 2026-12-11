using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using AgentView.Core.Issues;
using AgentView.Core.Types;
using AgentView.Installer;

namespace AgentView.App;

/// <summary>
/// Settings (F13, F16, F18, F20): sort key (ui.json list), overlay, scale (ui.json scales), auto start (registry value read
/// when the window opens), hook status with uninstall/reinstall, and the about tab (credits, data override location, app
/// issues, the remove-hooks-before-deleting notice).
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly App _host;
    private bool _loading;
    private long _issueVersion = -1;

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
        AutostartBox.Content = text.Get(UiKeys.SettingsAutostart);
        DevModeBox.Content = text.Get(UiKeys.SettingsDevMode);
        UninstallButton.Content = text.Get(UiKeys.SettingsUninstall);
        ReinstallButton.Content = text.Get(UiKeys.SettingsReinstall);
        UninstallNotice.Text = text.Get(UiKeys.SettingsUninstallNotice);
        AboutUninstallNotice.Text = text.Get(UiKeys.SettingsUninstallNotice);
        DataOverrideNotice.Text = text.Get(UiKeys.SettingsDataOverrideNotice);
        IssuesTitle.Text = text.Get(UiKeys.IssueListTitle);
        PreInstallText.Text = text.Get(UiKeys.IssuePreInstallHint);
        LogFolderButton.Content = text.Get(UiKeys.IssueOpenLog);
        LogFolderButton.Click += (_, _) => ShowIssueResult(_host.OpenLogFolder());
        CreditsView.Fill(CreditsPanel, host.Data.Credits);
        RefreshIssues();
        LoadValues();
        SetHookStatus(host.LastHookStatus);

        SortBox.SelectionChanged += (_, _) => Change(s => s.SortKey = (string)((ComboBoxItem)SortBox.SelectedItem).Tag);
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
        DevModeBox.Click += (_, _) => Change(s => s.DevMode = DevModeBox.IsChecked == true);
        UninstallButton.Click += (_, _) =>
        {
            InstallResult result = _host.UninstallHooks();
            HookResultText.Text = result.Ok ? _host.Text.Get(UiKeys.CommonDone) : _host.Text.Get(result.ReasonKey ?? "install.write_failed");
        };
        ReinstallButton.Click += (_, _) => Reinstall();
    }

    /// <summary>Selects tab (0 general, 1 hooks, 2 about).</summary>
    internal void SelectTab(int index)
    {
        Tabs.SelectedIndex = Math.Clamp(index, 0, Tabs.Items.Count - 1);
        AboutScroll.ScrollToTop();
    }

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

        // F18: the checkbox shows the real registry value read now (falls back to the saved flag when access is disabled).
        AutostartBox.IsChecked = AutoStart.Disabled ? settings.Autostart : AutoStart.IsEnabled();
        DevModeBox.IsChecked = settings.DevMode;
        _loading = false;
    }

    /// <summary>Redraws the app issue list when the ledger changed (F13).</summary>
    internal void RefreshIssues()
    {
        PreInstallText.Visibility = _host.PreInstallHint ? Visibility.Visible : Visibility.Collapsed;
        if (_issueVersion == _host.IssueVersion)
        {
            return;
        }

        _issueVersion = _host.IssueVersion;
        IssuesPanel.Children.Clear();
        IReadOnlyList<IssueRow> rows = _host.IssueRows();
        if (rows.Count == 0)
        {
            IssuesPanel.Children.Add(new TextBlock { Text = _host.Text.Get(UiKeys.IssueNone), TextWrapping = TextWrapping.Wrap });
            return;
        }

        foreach (IssueRow row in rows)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8), Opacity = row.Resolved ? 0.5 : 1 };
            string head = row.Kind + " · " + row.Time + (row.Resolved ? " · " + _host.Text.Get(UiKeys.IssueResolved) : string.Empty);
            panel.Children.Add(new TextBlock { Text = head, FontWeight = FontWeights.SemiBold });
            panel.Children.Add(new TextBlock { Text = row.Summary, TextWrapping = TextWrapping.Wrap });
            var buttons = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
            foreach (IssueButton button in row.Actions)
            {
                var control = new Button { Content = button.Label, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 8, 0) };
                string id = row.Id;
                IssueAction action = button.Action;
                control.Click += (_, _) => RunAction(id, action);
                buttons.Children.Add(control);
            }

            panel.Children.Add(buttons);
            IssuesPanel.Children.Add(panel);
        }
    }

    private void RunAction(string id, IssueAction action)
    {
        switch (action)
        {
            case IssueAction.OpenSettings:
                SelectTab(1);
                break;
            case IssueAction.ReinstallHooks:
                Reinstall();
                SelectTab(1);
                break;
            default:
                ShowIssueResult(_host.RunIssueAction(id, action));
                break;
        }

        RefreshIssues();
    }

    private void ShowIssueResult(bool ok)
    {
        IssueResultText.Text = ok ? string.Empty : _host.Text.Get(UiKeys.IssueActionFailed);
        IssueResultText.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Reinstall()
    {
        (InstallResult result, HookStatus status) = _host.InstallHooks();
        HookResultText.Text = result.Ok ? _host.StatusText(status) : _host.Text.Get(result.ReasonKey ?? "install.write_failed");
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
