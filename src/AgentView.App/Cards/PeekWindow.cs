using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using AgentView.App.Win32;
using AgentView.Core.Types;
using WinForms = System.Windows.Forms;

namespace AgentView.App.Cards;

/// <summary>
/// The peek alert (R57, F13): the calling session's portrait sticks half out of the screen edge while the band is stowed.
/// A click opens the response; a leftward drag brings the band back. No rule is decided here (<c>PeekModel</c> decides).
/// </summary>
internal sealed class PeekWindow : Window
{
    private const double Disc = 70;
    private const double Half = 35;
    private readonly Action<string, string?> _onClick;
    private readonly Action _onPull;
    private string _sid = string.Empty;
    private string? _aid;
    private Point? _press;
    private double _dpr = 1;

    internal PeekWindow(Action<string, string?> onClick, Action onPull)
    {
        _onClick = onClick;
        _onPull = onPull;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        SourceInitialized += (_, _) => NativeMethods.AddExStyle(new WindowInteropHelper(this).Handle, NativeMethods.WsExToolWindow);
        SizeChanged += (_, _) => Place();
        PreviewMouseLeftButtonDown += (_, e) => _press = PointToScreen(e.GetPosition(this));
        PreviewMouseLeftButtonUp += OnRelease;
        PreviewMouseMove += OnMove;
    }

    internal string Sid => _sid;

    /// <summary>Shows the alert for a view; <paramref name="bottom"/> is the screen y (device pixels) it must stay above (the handle's top).</summary>
    internal void Show(PeekView v, double bottom, WinForms.Screen screen)
    {
        _sid = v.Sid;
        _aid = v.CallAid;
        _bottomPx = bottom;
        _screen = screen;
        _dpr = PresentationSource.FromVisual(this) is null ? 1 : VisualTreeHelper.GetDpi(this).DpiScaleX;

        var disc = new Ellipse
        {
            Width = Disc,
            Height = Disc,
            Fill = v.Portrait.GrayTint ? CardBandStyle.Ring : CardBandRenderer.PortraitFill(v.Portrait.CharId),
            Stroke = CardBandStyle.Call,
            StrokeThickness = 2,
            Effect = new DropShadowEffect { Color = Color.FromRgb(0xFF, 0xD3, 0x4A), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 },
        };
        var bubbleRow = new StackPanel { Orientation = Orientation.Horizontal };
        bubbleRow.Children.Add(new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Color.FromRgb(0xE0, 0xA0, 0x20)),
            Margin = new Thickness(0, 0, 6, 0),
            Child = new TextBlock { Text = "!", Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center },
        });
        bubbleRow.Children.Add(new TextBlock { Text = v.Label, Foreground = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22)), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        if (v.OthersCount > 0)
        {
            bubbleRow.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x35, 0x42)),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6, 0, 6, 0),
                Margin = new Thickness(6, 0, 0, 0),
                Child = new TextBlock { Text = "+" + v.OthersCount, Foreground = Brushes.White, FontSize = 11 },
            });
        }

        var bubble = new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 3, 8, 3),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 0, 0),
            Child = bubbleRow,
        };
        var tail = new Polygon
        {
            Points = new PointCollection { new Point(0, 0), new Point(5, 5), new Point(0, 10) },
            Fill = Brushes.White,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 15, 4, 0),
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Cursor = Cursors.Hand };
        row.Children.Add(bubble);
        row.Children.Add(tail);
        row.Children.Add(disc);
        // The window only covers the visible part: a neighbouring monitor must never show the half that sticks out.
        row.HorizontalAlignment = HorizontalAlignment.Left;
        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Content = new Grid { ClipToBounds = true, Width = Math.Max(1, row.DesiredSize.Width - Half), Children = { row } };
        if (!IsVisible)
        {
            Show();
        }

        Place();
    }

    private double _bottomPx;
    private WinForms.Screen? _screen;

    private void Place()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || ActualWidth <= 0 || _screen is null)
        {
            return;
        }

        System.Drawing.Rectangle wa = _screen.WorkingArea;
        double w = ActualWidth * _dpr;
        double h = ActualHeight * _dpr;
        double y = Math.Clamp(_bottomPx - h - (8 * _dpr), wa.Top, Math.Max(wa.Top, wa.Bottom - h));
        double x = wa.Right - w;
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, (int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(h),
                                   NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (_press is not Point press || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        Point now = PointToScreen(e.GetPosition(this));
        double dx = now.X - press.X;
        double dy = now.Y - press.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < 4 * _dpr)
        {
            return;
        }

        _press = null;
        if (AgentView.Core.Layout.BandStow.Decide(new BandStowInput(true, false, true, false, dx, dy)) == StowAction.Unstow)
        {
            _onPull();
        }
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        if (_press is null)
        {
            return;
        }

        _press = null;
        _onClick(_sid, _aid);
        e.Handled = true;
    }
}
