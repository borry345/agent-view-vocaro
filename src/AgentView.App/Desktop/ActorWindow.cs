using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AgentView.App.Win32;

namespace AgentView.App.Desktop;

/// <summary>
/// One transparent window per character. It never takes focus by itself and only moves itself; empty pixels let clicks through.
/// Mouse positions are reported in screen pixels.
/// </summary>
internal sealed class ActorWindow : Window
{
    /// <summary>Height above the body for the bubble (DIP).</summary>
    internal const double BubbleRoom = 70;

    private const long WsExNoActivate = 0x08000000L;

    private readonly Canvas _stage = new();
    private readonly Grid _bubbleHost = new() { Height = BubbleRoom };
    private readonly ActorBody _body;
    private readonly Image _mark = new() { Stretch = Stretch.Uniform, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private readonly Image _effect = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private (int X, int Y) _at = (int.MinValue, int.MinValue);
    private bool _pressed;
    private bool _allowClose;

    internal ActorWindow(ActorBody body)
    {
        _body = body;
        Title = "AgentView";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000;
        Top = -32000;
        Width = body.Layout.Width;
        Height = body.Layout.Height + BubbleRoom;

        Canvas.SetTop(body.Element, BubbleRoom);
        _stage.Children.Add(body.Element);
        _bubbleHost.Width = Width;
        _bubbleHost.Children.Add(Bubble);
        // The bubble sits just above the head, wherever the head is in this character's art.
        Canvas.SetTop(_bubbleHost, body.HeadTop - 4);
        _stage.Children.Add(_bubbleHost);
        RenderOptions.SetBitmapScalingMode(_effect, BitmapScalingMode.NearestNeighbor);
        _stage.Children.Add(_effect);
        _stage.Children.Add(_mark);
        Content = _stage;
    }

    internal bool MarkShown => _mark.Visibility == Visibility.Visible;

    internal bool EffectShown => _effect.Visibility == Visibility.Visible;

    /// <summary>Top of the head in window coordinates.</summary>
    private Point Head => new(_body.Layout.FootX, BubbleRoom + _body.HeadTop);

    /// <summary>The "?" or "!" picture bobbing over the head, or nothing.</summary>
    internal void ShowMark(ImageSource? picture, double size, double tSec)
    {
        if (picture is null)
        {
            _mark.Visibility = Visibility.Collapsed;
            return;
        }

        _mark.Source = picture;
        _mark.Width = size;
        _mark.Height = size;
        Canvas.SetLeft(_mark, Head.X - (size / 2));
        Canvas.SetTop(_mark, Head.Y - size - 2 - (Math.Abs(Math.Sin(tSec * Math.PI * 2)) * 6));
        _mark.Visibility = Visibility.Visible;
    }

    /// <summary>An effect picture whose anchor (fractions of its size) lies on the top of the head, or nothing.</summary>
    internal void ShowEffect(ImageSource? picture, double size, double anchorX, double anchorY)
    {
        if (picture is null)
        {
            _effect.Visibility = Visibility.Collapsed;
            return;
        }

        _effect.Source = picture;
        _effect.Width = size;
        _effect.Height = size;
        Canvas.SetLeft(_effect, Head.X - (anchorX * size));
        Canvas.SetTop(_effect, Head.Y - (anchorY * size));
        _effect.Visibility = Visibility.Visible;
    }

    internal event Action<Point>? Pressed;

    internal event Action<Point>? Moved;

    internal event Action<Point>? Lifted;

    internal event Action? RightClicked;

    internal SpeechBubble Bubble { get; } = new();

    /// <summary>Moves the window so that the character's feet are at (footX, footY) in screen pixels.</summary>
    internal void Place(double footX, double footY, double dpr)
    {
        var at = ((int)Math.Round(footX - (_body.Layout.FootX * dpr)), (int)Math.Round(footY - ((BubbleRoom + _body.Layout.FootY) * dpr)));
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (at == _at || hwnd == IntPtr.Zero)
        {
            return;
        }

        _at = at;
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, at.Item1, at.Item2, 0, 0,
            NativeMethods.SwpNoActivate | NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder);
    }

    internal void Shut()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(new WindowInteropHelper(this).Handle, NativeMethods.WsExToolWindow | WsExNoActivate);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Only the stage removes a character (Alt+F4 after its menu must not).
        e.Cancel = !_allowClose;
        base.OnClosing(e);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _pressed = true;
        CaptureMouse();
        Pressed?.Invoke(PointToScreen(e.GetPosition(this)));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressed)
        {
            Moved?.Invoke(PointToScreen(e.GetPosition(this)));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        End(PointToScreen(e.GetPosition(this)));
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        // Another window took the mouse mid drag: let the character go where it is.
        if (_pressed)
        {
            End(PointToScreen(e.GetPosition(this)));
        }
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        e.Handled = true;
        RightClicked?.Invoke();
    }

    private void End(Point at)
    {
        if (!_pressed)
        {
            return;
        }

        _pressed = false;
        ReleaseMouseCapture();
        Lifted?.Invoke(at);
    }
}
