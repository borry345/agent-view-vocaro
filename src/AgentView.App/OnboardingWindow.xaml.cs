using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AgentView.Core.Types;
using AgentView.Installer;

namespace AgentView.App;

/// <summary>
/// First-run onboarding (F16), three pages: (1) miku + room preview + onboarding.line1..3, (2) hook install with explicit
/// consent (settings.json is not touched before the button, TA16-4), progress, failure reason and retry, "next" disabled until
/// installed, restart hint, (3) unofficial notice and credits from credits.json. Finish hands over to App.FinishOnboarding.
/// </summary>
public partial class OnboardingWindow : Window
{
    private const int PreviewScale = 3;

    private readonly App _host;
    private int _page;
    private bool _installed;
    private bool _finished;

    internal OnboardingWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        UiText text = host.Text;
        Title = text.Get(UiKeys.OnboardingTitle);
        Line1.Text = text.Get("onboarding.line1");
        Line2.Text = text.Get("onboarding.line2");
        Line3.Text = text.Get("onboarding.line3");
        InstallTitle.Text = text.Get(UiKeys.OnboardingInstallTitle);
        InstallBody.Text = text.Get(UiKeys.OnboardingInstallBody);
        InstallButton.Content = text.Get(UiKeys.OnboardingInstallButton);
        RestartHint.Text = text.Get("onboarding.restart_hint");
        CreditsTitle.Text = text.Get(UiKeys.OnboardingCreditsTitle);
        BackButton.Content = text.Get(UiKeys.OnboardingBack);
        CreditsView.Fill(CreditsPanel, host.Data.Credits);
        Preview.Source = RenderPreview(host);
        BackButton.Click += (_, _) => GoTo(_page - 1);
        NextButton.Click += (_, _) => OnNext();
        InstallButton.Click += (_, _) => OnInstall();
        Closed += (_, _) =>
        {
            if (!_finished)
            {
                Core.Logging.AppLog.Write(Core.Logging.LogLevel.Info, App.LogCategory, "Onboarding window closed before finishing.");
            }
        };
        GoTo(0);
    }

    /// <summary>Builds the page 1 preview: the default room with miku resting (data defaults only, no game state).</summary>
    internal static BitmapSource RenderPreview(App host)
    {
        ArgumentNullException.ThrowIfNull(host);
        GameData data = host.Data;
        string first = data.Characters.Characters.Any(c => c.Id == "miku") ? "miku" : data.Characters.Characters[0].Id;
        CharacterDef def = data.Characters.Characters.First(c => c.Id == first);
        var roster = new List<RosterEntry> { new(first, 1, 0, def.DefaultSkin, null, false) };
        var furniture = data.Furniture.Defaults.Select((d, i) => new FurnitureView("preview-" + i, d.DefId, d.Placed, null, true)).ToList();
        var model = new BandModel(0, data.Dorm.Grades[0].Grade, 0, roster, Array.Empty<SessionView>(), Array.Empty<Assignment>(),
                                  Array.Empty<string>(), data.Ui.DefaultSort, null, null, Furniture: furniture);
        BandScene scene = BandScene.Build(model, data, host.Text, false, null, null);
        var art = new ArtImage(scene.ArtWidth, BandMetrics.ArtHeight);
        BandRenderer.Render(art, scene, host.Sprites, data.Poses, 0, Math.Max(1, data.Ui.AnimationFps));
        var bitmap = new WriteableBitmap(art.Width, art.Height, 96, 96, PixelFormats.Pbgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, art.Width, art.Height), art.Pixels, art.Width * 4, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private void GoTo(int page)
    {
        _page = Math.Clamp(page, 0, 2);
        PageIntro.Visibility = _page == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageInstall.Visibility = _page == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageCredits.Visibility = _page == 2 ? Visibility.Visible : Visibility.Collapsed;
        BackButton.IsEnabled = _page > 0;
        NextButton.Content = _host.Text.Get(_page == 2 ? UiKeys.OnboardingFinish : UiKeys.OnboardingNext);
        NextButton.IsEnabled = _page != 1 || _installed;
        if (_page == 0 && Preview.Source is BitmapSource source)
        {
            Preview.Width = source.PixelWidth * PreviewScale;
            Preview.Height = source.PixelHeight * PreviewScale;
        }
    }

    private void OnNext()
    {
        if (_page < 2)
        {
            GoTo(_page + 1);
            return;
        }

        _finished = true;
        Close();
        _host.FinishOnboarding();
    }

    private void OnInstall()
    {
        UiText text = _host.Text;
        InstallButton.IsEnabled = false;
        InstallProgress.Visibility = Visibility.Visible;
        InstallResult.Text = text.Get(UiKeys.OnboardingInstalling);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            (InstallResult result, HookStatus status) = _host.InstallHooks();
            InstallProgress.Visibility = Visibility.Collapsed;
            if (result.Ok)
            {
                _installed = true;
                InstallResult.Text = text.Get(UiKeys.OnboardingInstallOk) + " " + _host.StatusText(status);
                BackupNotice.Text = result.BackupPath is null ? string.Empty : text.Format(UiKeys.OnboardingBackupNotice, ("path", result.BackupPath));
                InstallButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                InstallResult.Text = text.Get(result.ReasonKey ?? "install.write_failed");
                InstallButton.Content = text.Get(UiKeys.OnboardingInstallRetry);
                InstallButton.IsEnabled = true;
            }

            NextButton.IsEnabled = _installed;
        }), System.Windows.Threading.DispatcherPriority.Background);
    }
}
