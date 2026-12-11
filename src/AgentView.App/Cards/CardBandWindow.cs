using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AgentView.App.Win32;
using AgentView.Core.Control;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Rect = AgentView.Core.Types.Rect;
using MenuItem = System.Windows.Controls.MenuItem;
using WinForms = System.Windows.Forms;

namespace AgentView.App.Cards;

/// <summary>
/// The live band (F13, F22): one transparent topmost window on the right edge of a work area. It draws the card band through
/// <see cref="CardBandPresenter"/>, moves vertically by dragging, stows into the edge leaving a handle (R55, R56) and keeps the
/// bottom edge as the saved value. No game rule is computed here.
/// </summary>
internal sealed class CardBandWindow : Window, IBandActions
{
    private readonly App _host;
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private TuckState _tuck = new();
    private bool _tuckLoaded;
    private BandModel? _model;
    private ResponseWindow? _response;
    private Point? _replyAnchor;
    private int? _responsePid;
    private string? _replySid;
    private string? _replyAid;
    private BandCards? _cards;
    private PeekWindow? _peek;
    private long? _peekT0;
    private double _dpr = 1;
    private double _bottom = double.NaN;
    private Point? _press;
    private bool _dragging;
    private StowAction _dragAction = StowAction.None;
    private double _dragStartBottom;
    private Point _dragStartScreen;
    private readonly Grid _stage = new() { ClipToBounds = true };
    private bool? _lastStowed;
    private bool _sliding;
    private bool _rebuildPending;

    internal CardBandWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Title = "agentview";
        UseLayoutRounding = true;
        SourceInitialized += (_, _) => NativeMethods.AddExStyle(new WindowInteropHelper(this).Handle, NativeMethods.WsExToolWindow);
        SizeChanged += (_, _) => Reposition();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(new Action(ApplyScale));
        PreviewMouseLeftButtonDown += OnPress;
        PreviewMouseMove += OnMove;
        PreviewMouseLeftButtonUp += OnRelease;
        IsVisibleChanged += (_, _) => UpdatePeek();
        MouseLeave += (_, _) =>
        {
            if (_rebuildPending && _model is not null)
            {
                Render(_model, true);
            }
        };
        Content = _stage;
    }

    internal void ShowBand()
    {
        if (!IsVisible)
        {
            Show();
        }

        ApplyScale();
    }

    internal void ApplyScale()
    {
        _dpr = PresentationSource.FromVisual(this) is null ? 1 : VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (_model is not null)
        {
            Render(_model, true);
        }

        Reposition();
    }

    /// <summary>Draws a snapshot (called from the 1 s refresh and after every command).</summary>
    internal void Render(BandModel model, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        SaveSettings s = _host.Settings;
        if (!_tuckLoaded)
        {
            _tuck = TuckState.FromSave(_host.SavedTucked);
            _tuckLoaded = true;
        }

        long now = _host.Clock.WallMs();
        BarScope scope = s.BarScope == "everyone" ? BarScope.Everyone : BarScope.SessionsOnly;
        LabelSource label = s.LabelSource == "folder" ? LabelSource.Folder : LabelSource.Title;
        double height = AvailableHeight() / _dpr;
        var ui = new BandUiState(scope, label, new HashSet<string>(_tuck.Keys, StringComparer.Ordinal), _expanded, height, false, _host.UnresolvedIssues);
        CardBandPresenter.Built built = CardBandPresenter.Build(model, now, _host.Data, ui, _host.Text, this);
        if (_cards is not null)
        {
            if (_tuck.AutoRelease(_cards, built.Cards).Count > 0)
            {
                _host.SaveTuck(_tuck.ToSave());
            }
        }
        else if (_tuck.PruneNullSids(built.Cards))
        {
            _host.SaveTuck(_tuck.ToSave());
        }

        _cards = built.Cards;
        if (_response is not null)
        {
            ShowReply();
        }

        UpdatePeek();
        if (_sliding)
        {
            return;
        }

        FrameworkElement hud = Find(built.Element, "hud");
        hud.ContextMenu = HudMenu();
        FrameworkElement band = WithStowTab(built.Element);
        if (_lastStowed is bool previous && previous != s.BandStowed && _stage.Children.Count > 0)
        {
            _lastStowed = s.BandStowed;
            Slide(band, s.BandStowed);
            return;
        }

        _lastStowed = s.BandStowed;

        // A rebuild would close an open tooltip or menu (flicker), so it waits while the pointer is over the band.
        if (!force && IsMouseOver && _stage.Children.Count > 0 && !s.BandStowed)
        {
            _rebuildPending = true;
            return;
        }

        _rebuildPending = false;
        SetStage(s.BandStowed ? Handle() : band);
    }

    private void SetStage(FrameworkElement content)
    {
        _stage.Children.Clear();
        _stage.Children.Add(content);
    }

    /// <summary>A small tab on the band's left side (the band itself touches the screen edge); a click stows the band (a drag to the right does too).</summary>
    private FrameworkElement WithStowTab(FrameworkElement band)
    {
        UiBandDefaults? b = _host.Data.Ui.Band;
        var tab = new Border
        {
            Width = b is { HandleWidth: > 0 } ? b.HandleWidth : 14,
            Height = b is { HandleHeight: > 0 } ? b.HandleHeight : 56,
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x3A, 0x2E, 0x22)),
            CornerRadius = new CornerRadius(6, 0, 0, 6),
            // Centered like the stowed handle: Slide keeps the same center line across stow and unstow.
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = "▸",
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        tab.MouseLeftButtonUp += (_, e) =>
        {
            ApplyStow(StowAction.Stow);
            e.Handled = true;
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(tab);
        row.Children.Add(band);
        return row;
    }

    /// <summary>Slides the band out to the right edge and the handle in, or the reverse. Only the stage width is animated.</summary>
    private void Slide(FrameworkElement band, bool toStowed)
    {
        _sliding = true;
        FrameworkElement incoming = toStowed ? Handle() : band;
        double outWidth = Math.Max(1, _stage.ActualWidth);
        incoming.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double inWidth = Math.Max(1, incoming.DesiredSize.Width);
        // The handle and the band share one center line, so the handle sits level with the band's tab.
        double centerY = CurrentBottom() - (ActualHeight * _dpr / 2);
        double inHeight = incoming.DesiredSize.Height * _dpr;

        void Finish()
        {
            _stage.ClearValue(WidthProperty);
            _sliding = false;
            SaveBottom();
            if (_model is not null)
            {
                Render(_model, true);
            }
        }

        void SlideIn()
        {
            _bottom = centerY + (inHeight / 2);
            SetStage(incoming);
            _stage.Width = 1;
            Animate(w => _stage.Width = w, 1, inWidth, 160, Finish);
        }

        _stage.Width = outWidth;
        Animate(w => _stage.Width = w, outWidth, 1, 160, SlideIn);
    }

    private void Animate(Action<double> set, double from, double to, int ms, Action done)
    {
        // Frame counting, not a clock (R6): the motion is cosmetic and may run a little slow under load.
        int frame = 0;
        int frames = Math.Max(1, ms / 15);
        var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        timer.Tick += (_, _) =>
        {
            frame++;
            double t = Math.Min(1, frame / (double)frames);
            double eased = 1 - Math.Pow(1 - t, 3);
            set(from + ((to - from) * eased));
            if (t >= 1)
            {
                timer.Stop();
                done();
            }
        };
        timer.Start();
    }

    /// <summary>R57: shows or hides the peek alert from <see cref="PeekModel"/>; the App only keeps the period start.</summary>
    private void UpdatePeek()
    {
        SaveSettings s = _host.Settings;
        long now = _host.Clock.WallMs();
        TimingConfig t = _host.Data.Timing;
        PeekView? view = null;
        if (_cards is not null && IsVisible && t.PeekPeriodSec > 0)
        {
            var clock = new PeekClock(_peekT0, s.BandStowed, s.BandHidden, _response is not null, Win32.FullscreenProbe.IsFullscreenInFront());
            view = PeekModel.Build(_cards.Members ?? _cards.Visible, clock, now, new PeekConfig(t.PeekPeriodSec, t.PeekShowSec));
        }

        if (view is null)
        {
            _peekT0 = null;
        }
        else
        {
            _peekT0 ??= now;
        }

        if (view is null || !view.Shown)
        {
            _peek?.Hide();
            return;
        }

        _peek ??= new PeekWindow((sid, aid) => Reply(sid, aid), () => _host.ChangeSettings(st => st.BandStowed = false));
        WinForms.Screen screen = CurrentScreen();
        _peek.Show(view, CurrentBottom() - (Handle().Height * _dpr), CurrentBottom(), screen);
    }

    // ---- IBandActions ------------------------------------------------------------------------------------------------

    public void Reply(string sid, string? aid) => Reply(sid, aid, null);

    public void Assign(string sid, string charId) => _host.RunCommand(new Command(CommandKinds.Assign, charId, sid));

    /// <summary>The reply window beside a screen point (a desktop character) or, without one, beside the card.</summary>
    internal void Reply(string sid, string? aid, Point? anchorPx)
    {
        _replySid = sid;
        _replyAid = aid;
        _replyAnchor = anchorPx;
        _response?.Close();
        ShowReply();
    }

    /// <summary>The work area a reply is kept in: the one holding the anchor, otherwise the band's.</summary>
    internal static System.Drawing.Rectangle ReplyArea(Point? anchorPx, IReadOnlyList<System.Drawing.Rectangle> workAreas,
                                                       System.Drawing.Rectangle bandArea)
    {
        if (anchorPx is { } p)
        {
            foreach (System.Drawing.Rectangle area in workAreas)
            {
                if (area.Contains((int)p.X, (int)p.Y))
                {
                    return area;
                }
            }
        }

        return bandArea;
    }

    /// <summary>Looked up among all members, so a hidden, tucked or overflowing card can still be answered.</summary>
    internal static SessionCard? ReplyCard(BandCards cards, string sid) =>
        (cards.Members ?? cards.Visible).FirstOrDefault(c => c.Sid == sid);

    private void ShowReply()
    {
        SessionCard? card = _replySid is null || _cards is null ? null : ReplyCard(_cards, _replySid);
        if (card is null || _model is null)
        {
            _response?.Close();
            return;
        }

        if (_response is null || _responsePid != card.HostPid)
        {
            _response?.Close();
            _responsePid = card.HostPid;
            var opened = new ResponseWindow(_host.Text, card.HostPid, OpenTerminal);
            opened.Closed += (_, _) =>
            {
                if (ReferenceEquals(_response, opened))
                {
                    _response = null;
                }
            };
            _response = opened;
        }

        _response.Apply(ReplyContent.For(card, _replyAid, _model, _host.Text, _host.Clock.WallMs(), _host.Asks), card.Label);
        if (!_response.IsVisible)
        {
            OpenBeside(_response, card);
        }
    }

    /// <summary>F22: first shown left of the clicked card, inside the screen. Activated so that Esc reaches it.</summary>
    private void OpenBeside(ResponseWindow window, SessionCard card)
    {
        FrameworkElement? anchor = FindCard(_stage, card.Sid);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Opacity = 0;
        window.Show();
        System.Drawing.Rectangle wa = ReplyArea(_replyAnchor, WinForms.Screen.AllScreens.Select(s => s.WorkingArea).ToList(),
                                                CurrentScreen().WorkingArea);
        // The character may be on another monitor than the band, with its own scale.
        double dpr = _replyAnchor is { } p ? MonitorDpi.ScaleAt(p.X, p.Y) : _dpr;
        Point at = _replyAnchor
            ?? (anchor is { IsVisible: true } ? anchor.PointToScreen(default) : new Point(wa.Right, CurrentBottom() - (window.ActualHeight * _dpr)));
        Rect r = ReplyPlacement.Place(new Rect(at.X, at.Y, 0, 0), window.ActualWidth * dpr, window.ActualHeight * dpr,
                                      new Rect(wa.X, wa.Y, wa.Width, wa.Height), 8 * dpr);
        NativeMethods.SetWindowPos(new WindowInteropHelper(window).Handle, IntPtr.Zero, (int)Math.Round(r.X), (int)Math.Round(r.Y), 0, 0,
                                   NativeMethods.SwpNoZOrder | SwpNoSize);
        window.Opacity = 1;
        window.Activate();
    }

    private const uint SwpNoSize = 0x0001;

    private static FrameworkElement? FindCard(DependencyObject root, string? sid)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is FrameworkElement fe)
            {
                if (fe is { Uid: "card", Tag: SessionCard c } && c.Sid == sid)
                {
                    return fe;
                }

                if (FindCard(fe, sid) is { } deeper)
                {
                    return deeper;
                }
            }
        }

        return null;
    }

    public void OpenTerminal(int pid)
    {
        try
        {
            using Process p = Process.GetProcessById(pid);
            IntPtr h = p.MainWindowHandle;
            if (h != IntPtr.Zero)
            {
                if (IsIconic(h))
                {
                    ShowWindow(h, SwRestore);
                }

                SetForegroundWindow(h);
            }
        }
        catch (ArgumentException)
        {
            // The process already ended.
        }
    }

    public void ShowInDorm(string charId) => _host.OpenShop(ShopTab.Dorm);

    public void Tuck(string key)
    {
        if (_tuck.Tuck(key, _cards?.Visible.Any(c => c.IsNull && c.Sid == key) == true))
        {
            _host.SaveTuck(_tuck.ToSave());
        }

        if (_model is not null)
        {
            Render(_model, true);
        }
    }

    public void ToggleTree(string sid)
    {
        if (!_expanded.Remove(sid))
        {
            _expanded.Add(sid);
        }

        if (_model is not null)
        {
            Render(_model, true);
        }
    }

    // ---- drag, stow -------------------------------------------------------------------------------------------------

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        _press = PointToScreen(e.GetPosition(this));
        _dragging = false;
        _dragAction = StowAction.None;
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (_press is not Point press || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        Point now = PointToScreen(e.GetPosition(this));
        double threshold = (_host.Data.Ui.Drag?.Threshold ?? 4) * _dpr;
        if (!_dragging)
        {
            if (!DragGesture.Exceeds(new PointD(press.X, press.Y), new PointD(now.X, now.Y), threshold))
            {
                return;
            }

            _dragging = true;
            _dragStartBottom = CurrentBottom();
            _dragStartScreen = press;
            _dragAction = BandStow.Decide(new BandStowInput(_host.Settings.BandStowed, _host.Settings.BandLocked, false, false,
                                                            now.X - press.X, now.Y - press.Y));
            CaptureMouse();
            ApplyStow(_dragAction);
        }

        if (_dragAction == StowAction.Move)
        {
            _bottom = _dragStartBottom + (now.Y - _dragStartScreen.Y);
            Reposition();
        }
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        bool wasDragging = _dragging;
        _press = null;
        _dragging = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        if (wasDragging)
        {
            if (_dragAction == StowAction.Move)
            {
                SaveBottom();
            }

            e.Handled = true;
            return;
        }

        if (_host.Settings.BandStowed)
        {
            ApplyStow(BandStow.Decide(new BandStowInput(true, _host.Settings.BandLocked, false, true, 0, 0)));
            e.Handled = true;
            return;
        }

        switch (ChipUidAt(e.OriginalSource as DependencyObject))
        {
            case "app_warning":
                _host.OpenSettings(true);
                e.Handled = true;
                break;
            case "tucked_chip":
                UntuckAll();
                e.Handled = true;
                break;
        }
    }

    /// <summary>TA13-27: the tucked count chip unfolds every card.</summary>
    public void UntuckAll()
    {
        _tuck.Clear();
        _host.SaveTuck(_tuck.ToSave());
        if (_model is not null)
        {
            Render(_model, true);
        }
    }

    private static string? ChipUidAt(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is FrameworkElement { Uid: "app_warning" or "tucked_chip" } fe)
            {
                return fe.Uid;
            }

            node = node is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }

    private void ApplyStow(StowAction action)
    {
        if (action is not (StowAction.Stow or StowAction.Unstow))
        {
            return;
        }

        bool stow = action == StowAction.Stow;
        _host.ChangeSettings(s => s.BandStowed = stow);
    }

    private FrameworkElement Handle()
    {
        UiBandDefaults? b = _host.Data.Ui.Band;
        double w = b is { HandleWidth: > 0 } ? b.HandleWidth : 14;
        double h = b is { HandleHeight: > 0 } ? b.HandleHeight : 56;
        return new Border
        {
            Width = w,
            Height = h,
            Background = new SolidColorBrush(Color.FromArgb(0xE0, 0x3A, 0x2E, 0x22)),
            CornerRadius = new CornerRadius(6, 0, 0, 6),
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = "◂",
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    // ---- placement --------------------------------------------------------------------------------------------------

    private WinForms.Screen CurrentScreen()
    {
        BandPosition? saved = _host.Settings.BandPos;
        WinForms.Screen? screen = saved is null ? null : WinForms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == saved.ScreenName);
        return screen ?? WinForms.Screen.PrimaryScreen ?? WinForms.Screen.AllScreens[0];
    }

    private double AvailableHeight() => CurrentScreen().WorkingArea.Height;

    private double CurrentBottom()
    {
        if (!double.IsNaN(_bottom))
        {
            return _bottom;
        }

        System.Drawing.Rectangle wa = CurrentScreen().WorkingArea;
        BandPosition? saved = _host.Settings.BandPos;
        return saved is not null && wa.Contains(wa.Left, saved.Bottom - 1) ? saved.Bottom : wa.Bottom;
    }

    private void Reposition()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || ActualWidth <= 0)
        {
            return;
        }

        System.Drawing.Rectangle wa = CurrentScreen().WorkingArea;
        double w = ActualWidth * _dpr;
        double h = ActualHeight * _dpr;
        Rect r = BandPlacement.Place(CurrentBottom(), w, h, new Rect(wa.X, wa.Y, wa.Width, wa.Height));
        _bottom = r.Y + r.H;
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, (int)Math.Round(r.X), (int)Math.Round(r.Y), (int)Math.Round(w), (int)Math.Round(h),
                                   NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
    }

    private void SaveBottom()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        WinForms.Screen screen = WinForms.Screen.FromHandle(hwnd);
        _host.SaveBandPosition(new BandPosition(screen.DeviceName, (int)Math.Round(_bottom)));
    }

    // ---- HUD menu ---------------------------------------------------------------------------------------------------

    private ContextMenu HudMenu()
    {
        UiText t = _host.Text;
        var menu = new ContextMenu();
        menu.Items.Add(Item(t.Get(UiKeys.TrayShop), () => _host.OpenShop(ShopTab.Furniture)));
        if (_host.DormShown)
        {
            menu.Items.Add(Item(t.Get(UiKeys.TrayDorm), () => _host.OpenShop(ShopTab.Dorm)));
        }

        menu.Items.Add(Item(t.Get(UiKeys.TrayRecruit), () => _host.OpenShop(ShopTab.Recruit)));
        menu.Items.Add(Item(t.Get(UiKeys.TraySettings), () => _host.OpenSettings(false)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(t.Get(UiKeys.TrayHideBand), () => _host.ToggleBandHidden()));
        return DarkMenu.Apply(menu);
    }

    private static MenuItem Item(string header, Action click)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => click();
        return item;
    }

    private static FrameworkElement Find(DependencyObject root, string uid)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is FrameworkElement fe)
            {
                if (fe.Uid == uid)
                {
                    return fe;
                }

                FrameworkElement? deeper = TryFind(fe, uid);
                if (deeper is not null)
                {
                    return deeper;
                }
            }
        }

        return (FrameworkElement)root;
    }

    private static FrameworkElement? TryFind(DependencyObject root, string uid)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is FrameworkElement fe)
            {
                if (fe.Uid == uid)
                {
                    return fe;
                }

                FrameworkElement? deeper = TryFind(fe, uid);
                if (deeper is not null)
                {
                    return deeper;
                }
            }
        }

        return null;
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
