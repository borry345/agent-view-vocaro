using System;
using System.Windows;
using AgentView.Installer;

namespace AgentView.App;

/// <summary>
/// Hook gate guide (F1, F16, F17): shown instead of the band while CheckStatus is not Ok. The reinstall button is the explicit
/// consent; on success the gate reopens through App.InstallHooks (GateReopened, then the worker resumes).
/// </summary>
public partial class InstallGuideWindow : Window
{
    private readonly App _host;

    internal InstallGuideWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        UiText text = host.Text;
        Title = text.Get(UiKeys.GuideTitle);
        BodyText.Text = text.Get(UiKeys.GuideBody);
        ReinstallButton.Content = text.Get(UiKeys.GuideReinstall);
        RestartHint.Text = text.Get("onboarding.restart_hint");
        ReinstallButton.Click += (_, _) =>
        {
            (InstallResult result, HookStatus status) = _host.InstallHooks();
            ResultText.Text = result.Ok ? _host.StatusText(status) : text.Get(result.ReasonKey ?? "install.write_failed");
        };
    }

    /// <summary>Shows the current hook status.</summary>
    internal void SetStatus(HookStatus status)
    {
        StatusLine.Text = _host.Text.Format(UiKeys.SettingsHookStatus, ("status", _host.StatusText(status)));
    }
}
