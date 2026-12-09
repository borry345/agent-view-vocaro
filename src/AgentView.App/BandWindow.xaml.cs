using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AgentView.App.Win32;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace AgentView.App;

/// <summary>
/// The band (F13): a transparent, topmost, tool window that shows the room at art resolution scaled by an integer physical
/// factor P = round(S x dpr) with nearest-neighbour sampling (DPI plan 1, M16). Bodies come from BodyLayout via BandScene.
/// Left click on a body = talk, right click = unit menu, null bodies ignore clicks (TA13-5), dragging the room moves the
/// band. Click-through relies on plan 1 (alpha 0 pixels of a layered window pass hit testing, M7).
/// </summary>
public partial class BandWindow : Window
{
    private readonly App _host;
    private readonly DispatcherTimer _anim;
    private ArtImage? _art;
    private WriteableBitmap? _bitmap;
    private BandScene? _scene;
    private string? _lastSignature;
    private long _animTick;
    private int _p = 1;
    private double _dpr = 1;
    private bool _reactionArmed;
    private Reaction? _reaction;
    private string? _reactionChar;
    private long _reactionUntilMono;
    private BandModel? _model;
    private string? _placedKey;
    private long _nextHudPreviewMono = long.MinValue;

    internal BandWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        int fps = Math.Max(1, host.Data.Ui.AnimationFps);
        _anim = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0 / fps) };
        _anim.Tick += (_, _) => OnAnimationTick();
        SourceInitialized += OnSourceInitialized;
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(new Action(ApplyScale));
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        Root.MouseLeftButtonDown += OnLeftDown;
        Root.MouseRightButtonUp += OnRightUp;
        ShopButton.Click += (_, _) => _host.OpenShop(0);
        DormButton.Click += (_, _) => _host.OpenShop(3);
        RecruitButton.Click += (_, _) => _host.OpenShop(4);
        SettingsButton.Click += (_, _) => _host.OpenSettings(false);
        ShopButton.ToolTip = _host.Text.Get(UiKeys.TrayShop);
        DormButton.ToolTip = _host.Text.Get(UiKeys.TrayDorm);
        RecruitButton.ToolTip = _host.Text.Get(UiKeys.TrayRecruit);
        SettingsButton.ToolTip = _host.Text.Get(UiKeys.TraySettings);
    }

    /// <summary>True while the 4 fps animation timer runs (TA17-3 observation point).</summary>
    internal bool AnimationRunning => _anim.IsEnabled;

    /// <summary>Shows the band and places it (saved position or primary work area bottom-left).</summary>
    internal void ShowBand()
    {
        if (!IsVisible)
        {
            Show();
        }

        ApplyScale();
    }

    /// <summary>Arms the reaction display for the next render (called right after Engine.Command).</summary>
    internal void NoteReaction() => _reactionArmed = true;

    /// <summary>Recomputes P and sizes from settings.scale and the current DPI, then redraws and repositions.</summary>
    internal void ApplyScale()
    {
        _dpr = PresentationSource.FromVisual(this) is null ? 1 : VisualTreeHelper.GetDpi(this).DpiScaleX;
        _p = BandMetrics.PhysicalScale(_host.Data.Ui.DefaultScale, _dpr);
        _lastSignature = null;
        _placedKey = null;
        if (_model is not null)
        {
            Render(_model);
        }

        Reposition();
    }

    /// <summary>Draws a snapshot. Skips work when nothing visible changed (F17 idle CPU).</summary>
    internal void Render(BandModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        long mono = _host.Clock.MonoMs();
        if (_reactionArmed)
        {
            _reactionArmed = false;
            if (model.LastReaction is not null)
            {
                _reaction = model.LastReaction;
                _reactionChar = model.LastReactionCharId;
                _reactionUntilMono = mono + (Math.Max(1, _host.Data.Chronicle.Subtitle.DisplaySec) * 1_000L);
            }
        }

        if (_reaction is not null && mono >= _reactionUntilMono)
        {
            _reaction = null;
            _reactionChar = null;
        }

        if (!IsVisible)
        {
            return;
        }

        if (mono >= _nextHudPreviewMono)
        {
            // TA5-1: HUD tooltips carry the Preview refusal reason; at most once per second (never per animation frame).
            _nextHudPreviewMono = mono + 1_000;
            UpdateHudTooltips(model);
        }

        BandScene scene = BandScene.Build(model, _host.Data, _host.Text, _host.Data.Ui.OverlayDefault,
                                          _reaction, _reactionChar);
        string signature = scene.Signature + "|" + _p + "|" + _dpr.ToString(CultureInfo.InvariantCulture)
                           + "|" + model.Balance + "|" + model.GameDay;
        if (signature == _lastSignature)
        {
            return;
        }

        _lastSignature = signature;
        _scene = scene;
        Paint();
        BuildTexts(model);
        string placed = scene.ArtWidth + "x" + _p;
        if (placed != _placedKey)
        {
            // First paint, grade change or scale/DPI change: the physical size changed, so place the window again (F13).
            _placedKey = placed;
            Reposition();
        }
    }

    private double Unit => _p / (_dpr <= 0 ? 1 : _dpr);

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;

        // Alt+Tab exclusion (F13, M21). M7 toggle point: if plan 1 click-through fails, plan 3 adds WsExTransparent here while
        // the cursor is outside the room/bubble rectangles (checked on the animation timer) and removes it inside.
        NativeMethods.AddExStyle(hwnd, NativeMethods.WsExToolWindow);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(ApplyScale));

    private void OnAnimationTick()
    {
        _animTick++;
        if (_scene is not null && IsVisible)
        {
            Paint();
        }
    }

    private void Paint()
    {
        if (_scene is null)
        {
            return;
        }

        int w = _scene.ArtWidth;
        int h = BandMetrics.ArtHeight;
        if (_art is null || _art.Width != w)
        {
            _art = new ArtImage(w, h);
            _bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
            Art.Source = _bitmap;
        }

        IReadOnlyList<int> frames = BandRenderer.Render(_art, _scene, _host.Sprites, _host.Data.Poses, _animTick, Math.Max(1, _host.Data.Ui.AnimationFps));
        _bitmap!.WritePixels(new Int32Rect(0, 0, w, h), _art.Pixels, w * 4, 0);
        double width = BandMetrics.Logical(w, _p, _dpr);
        double height = BandMetrics.Logical(h, _p, _dpr);
        Art.Width = width;
        Art.Height = height;
        Root.Width = width;
        Root.Height = height;
        Width = width;
        Height = height;

        bool run = AnimationGate.ShouldRun(frames);
        if (run != _anim.IsEnabled)
        {
            _anim.IsEnabled = run;
            AppLog.Write(LogLevel.Info, App.LogCategory, run ? "Animation timer started." : "Animation timer stopped.");
        }
    }

    private void BuildTexts(BandModel model)
    {
        if (_scene is null)
        {
            return;
        }

        double u = Unit;
        Texts.Children.Clear();
        foreach (SceneBody b in _scene.Bodies)
        {
            if (b.Bubble is string bubble)
            {
                var box = new Border
                {
                    Width = 14 * u,
                    Height = 10 * u,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(Math.Max(1, u / 2)),
                    CornerRadius = new CornerRadius(2 * u),
                    Child = new TextBlock
                    {
                        Text = bubble,
                        FontSize = 6 * u,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                };
                Place(box, (b.X + 9) * u, (b.Y - 11) * u);
            }

            if (b.Overlay is string overlay)
            {
                var label = new TextBlock
                {
                    Text = overlay,
                    FontSize = 5 * u,
                    Foreground = Brushes.White,
                    Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x20, 0x18, 0x10)),
                    MaxWidth = BandMetrics.ZoneWidth * u,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Padding = new Thickness(u / 2, 0, u / 2, 0),
                };
                Place(label, b.X * u, (BandMetrics.FloorTop + 1) * u);
            }

            if (b.Speech is string speech)
            {
                var talk = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(0xF0, 0xFF, 0xF8, 0xD8)),
                    BorderBrush = Brushes.SaddleBrown,
                    BorderThickness = new Thickness(Math.Max(1, u / 2)),
                    MaxWidth = 90 * u,
                    Child = new TextBlock { Text = speech, FontSize = 5 * u, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis },
                };
                Place(talk, Math.Max(0, b.X - 20) * u, 12 * u);
            }
        }

        if (_scene.Overflow > 0)
        {
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xE0, 0x30, 0x30, 0x38)),
                Padding = new Thickness(u, 0, u, 0),
                Child = new TextBlock
                {
                    Text = _host.Text.Format(UiKeys.BandOverflow, ("count", _scene.Overflow.ToString(CultureInfo.InvariantCulture))),
                    FontSize = 6 * u,
                    Foreground = Brushes.White,
                },
            };
            Place(badge, (BandMetrics.DoorX(_scene.FloorSlots) + 4) * u, (BandMetrics.BubbleStrip + 2) * u);
        }

        if (_scene.Caption is string caption)
        {
            var text = new TextBlock
            {
                Text = caption,
                FontSize = 5 * u,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(0xC0, 0x20, 0x18, 0x10)),
                Padding = new Thickness(u, 0, u, 0),
                MaxWidth = Math.Max(20, _scene.ArtWidth - 100) * u,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Place(text, BandMetrics.LeftWall * u, u);
        }

        UpdateHud(model, u);
    }

    private void UpdateHudTooltips(BandModel model)
    {
        UiText text = _host.Text;
        DormButton.ToolTip = ActionStates.HudTooltip(_host.Preview(new Command(CommandKinds.StartUpgrade)), text, UiKeys.TrayDorm);
        string? pick = model.RecruitCandidates is { Count: > 0 } candidates ? candidates[0] : null;
        RecruitButton.ToolTip = ActionStates.HudTooltip(_host.Preview(new Command(CommandKinds.Recruit, TargetId: pick)), text, UiKeys.TrayRecruit);
    }

    private void UpdateHud(BandModel model, double u)
    {
        BalanceText.Text = _host.Text.Format("currency.format", ("amount", model.Balance.ToString("N0", CultureInfo.InvariantCulture)));
        DayText.Text = BandScene.GameDayText(_host.Text, model);
        foreach (TextBlock t in new[] { BalanceText, DayText })
        {
            t.FontSize = 5 * u;
            t.Margin = new Thickness(u, 0, u, 0);
        }

        foreach (Border b in new[] { BalanceBox, DayBox })
        {
            b.Height = 9 * u;
            b.Margin = new Thickness(0, 0, u, 0);
        }

        foreach (Button button in new[] { ShopButton, DormButton, RecruitButton, SettingsButton })
        {
            button.Width = 9 * u;
            button.Height = 9 * u;
            button.FontSize = 5 * u;
            button.Margin = new Thickness(0, 0, u / 2, 0);
        }

        Hud.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double right = BandMetrics.Logical(_scene!.ArtWidth, _p, _dpr);
        Canvas.SetLeft(Hud, Math.Max(0, right - Hud.DesiredSize.Width - (2 * u)));
        Canvas.SetTop(Hud, 2 * u);
    }

    private void Place(UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        Texts.Children.Add(element);
    }

    private void Reposition()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || _scene is null)
        {
            return;
        }

        int w = _scene.ArtWidth * _p;
        int h = BandMetrics.ArtHeight * _p;
        (int x, int y) = TargetPosition(w, h);
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
    }

    // Right edge of the saved screen with the saved bottom, clamped into its work area; else primary bottom-right (F13).
    private (int X, int Y) TargetPosition(int w, int h)
    {
        BandPosition? saved = _host.Settings.BandPos;
        WinForms.Screen? screen = saved is null ? null : WinForms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == saved.ScreenName);
        if (saved is null || screen is null)
        {
            System.Drawing.Rectangle wa = (WinForms.Screen.PrimaryScreen ?? WinForms.Screen.AllScreens[0]).WorkingArea;
            return (Math.Max(wa.Left, wa.Right - w), wa.Bottom - h);
        }

        System.Drawing.Rectangle area = screen.WorkingArea;
        int x = Math.Max(area.Left, area.Right - w);
        int y = Math.Clamp(saved.Bottom - h, area.Top, Math.Max(area.Top, area.Bottom - h));
        return (x, y);
    }

    private void OnLeftDown(object sender, MouseButtonEventArgs e)
    {
        if (_scene is null)
        {
            return;
        }

        Point p = e.GetPosition(Art);
        SceneBody? body = _scene.HitTest(p.X / Unit, p.Y / Unit);
        if (body is not null)
        {
            // Null bodies swallow the click without any Engine.Command (TA13-5).
            e.Handled = true;
            if (BandScene.LeftClickCommand(body) is Command talk)
            {
                _host.RunCommand(talk);
            }

            return;
        }

        if (_scene.IsRoom(p.X / Unit, p.Y / Unit) && e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
            SavePosition();
            Reposition(); // snap to the right edge now, not at the next unrelated refresh (F13)
        }
    }

    private void OnRightUp(object sender, MouseButtonEventArgs e)
    {
        if (_scene is null || _model is null)
        {
            return;
        }

        Point p = e.GetPosition(Art);
        SceneBody? body = _scene.HitTest(p.X / Unit, p.Y / Unit);
        if (!BandScene.OpensMenu(body))
        {
            e.Handled = body is not null;
            return;
        }

        e.Handled = true;
        Point screen = PointToScreen(p);
        var menu = new UnitMenu(_host, body!.Placement, _model);
        menu.ShowAt(screen.X / _dpr, screen.Y / _dpr);
    }

    private void SavePosition()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out NativeMethods.Rect rect))
        {
            return;
        }

        WinForms.Screen screen = WinForms.Screen.FromHandle(hwnd);
        _host.SaveBandPosition(new BandPosition(screen.DeviceName, rect.Bottom));
    }
}
