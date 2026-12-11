using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AgentView.Core.Logging;
using AgentView.Core.Types;

namespace AgentView.App.Desktop;

/// <summary>A character without a rig: one picture (or a color disc with a letter) standing on its bottom centre.</summary>
internal sealed class PictureBody : ActorBody
{
    private static readonly Color[] Colors =
    {
        Color.FromRgb(0x4F, 0xB8, 0xB0), Color.FromRgb(0xE0, 0x6C, 0x75), Color.FromRgb(0x8E, 0x7C, 0xC3), Color.FromRgb(0xD9, 0x9A, 0x4E),
    };

    private const double SharedBodyScale = 0.72;

    private readonly Grid _surface;
    private readonly TranslateTransform _bob = new();
    private readonly RotateTransform _tilt;
    private string _motion = "stand";
    private double _t;

    private PictureBody(DesktopConfig cfg, ImageSource? picture, string? charId, bool gray)
    {
        double aspect = picture is null ? 1 : picture.Width / picture.Height;
        double h = cfg.DisplayHeight;
        Layout = ActorLayout.For(h * aspect, h, h * aspect / 2, h, h, cfg.MarginRatio);
        HasPicture = picture is not null;
        FrameworkElement art = picture is null ? Placeholder(charId, gray, h) : new Image { Source = picture, Stretch = Stretch.Uniform };
        art.Width = Layout.Art.Width;
        art.Height = Layout.Art.Height;
        art.HorizontalAlignment = HorizontalAlignment.Left;
        art.VerticalAlignment = VerticalAlignment.Top;
        art.Margin = new Thickness(Layout.Art.X, Layout.Art.Y, 0, 0);
        _tilt = new RotateTransform(0, Layout.Art.Width / 2, Layout.Art.Height);
        art.RenderTransform = new TransformGroup { Children = { _tilt, _bob } };
        _surface = new Grid { Width = Layout.Width, Height = Layout.Height };
        _surface.Children.Add(art);
    }

    internal bool HasPicture { get; }

    internal override FrameworkElement Element => _surface;

    internal override ActorLayout Layout { get; }

    // The placeholder disc fills only the lower part of its square.
    internal override double HeadTop => HasPicture ? Layout.Art.Y : Layout.Art.Y + (Layout.Art.Height * 0.45);

    internal static PictureBody Open(string? skinDir, string baseDir, string? charId, bool gray, DesktopConfig cfg)
    {
        ImageSource? picture = null;
        if (skinDir is not null)
        {
            picture = Picture(System.IO.Path.Combine(skinDir, "body.png")) ?? Picture(System.IO.Path.Combine(skinDir, "portrait.png"));
        }

        if (picture is null && Picture(System.IO.Path.Combine(baseDir, "body.png")) is { } shared)
        {
            // The shared body fills its picture; rigs leave room on their canvas.
            return new PictureBody(cfg with { DisplayHeight = cfg.DisplayHeight * SharedBodyScale }, shared, charId, gray);
        }

        return new PictureBody(cfg, picture, charId, gray);
    }

    internal override void Play(string motion)
    {
        if (motion != _motion)
        {
            _motion = motion;
            Restart();
        }
    }

    internal override void Restart() => _t = 0;

    internal override void Advance(double dtSec, bool faceLeft)
    {
        // A single picture is never mirrored: letters and ornaments on it would turn around.
        _t += dtSec;
        (_bob.Y, _tilt.Angle) = PictureMotion.At(_motion, _t);
    }

    private static ImageSource? Picture(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
#pragma warning disable CA1031 // any bad picture file means "no picture"
        catch (Exception ex)
#pragma warning restore CA1031
        {
            AppLog.Write(LogLevel.Warn, "desktop", "Picture did not load: " + ex.GetType().Name + ".");
            return null;
        }
    }

    private static FrameworkElement Placeholder(string? charId, bool gray, double height)
    {
        int hash = 0;
        foreach (char c in charId ?? string.Empty)
        {
            hash = unchecked((hash * 31) + c);
        }

        Color color = gray ? Color.FromRgb(0x8A, 0x8A, 0x8A) : Colors[(int)((uint)hash % Colors.Length)];
        var grid = new Grid();
        grid.Children.Add(new Ellipse { Fill = new SolidColorBrush(color), Width = height * 0.55, Height = height * 0.55, VerticalAlignment = VerticalAlignment.Bottom });
        grid.Children.Add(new TextBlock
        {
            Text = string.IsNullOrEmpty(charId) ? "?" : charId[..1].ToUpperInvariant(),
            FontSize = height * 0.24,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, height * 0.11),
        });
        return grid;
    }
}
