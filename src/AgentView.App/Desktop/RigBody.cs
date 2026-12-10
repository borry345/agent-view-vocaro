using System;
using System.Windows;
using AgentView.Core.Types;
using ChibiRig;
using ChibiRig.Wpf;
using SkiaSharp;

namespace AgentView.App.Desktop;

/// <summary>A rigged character played by chibi-rig. The app's own timer advances it, so it draws at the data frame rate.</summary>
internal sealed class RigBody : ActorBody
{
    private static readonly CommonMotions Common = CommonMotions.LoadDefault();

    private readonly ChibiPlayer _player;
    private readonly Surface _surface;
    private readonly double _headTop;
    private string _motion = string.Empty;

    internal RigBody(ChibiCharacter character, DesktopConfig cfg)
    {
        Layout = ActorLayout.For(character.CanvasWidth, character.CanvasHeight, character.Bones[0].PivotX, character.Bones[0].PivotY,
            cfg.DisplayHeight, cfg.MarginRatio);
        _player = new ChibiPlayer(character, Common);
        Play("stand");
        _surface = new Surface(this) { Width = Layout.Width, Height = Layout.Height };

        // Drawing once here also makes a broken character fail inside the loader's fallback instead of on screen.
        _headTop = MeasureHeadTop();
    }

    internal override FrameworkElement Element => _surface;

    internal override ActorLayout Layout { get; }

    internal override double HeadTop => _headTop;

    internal override void Play(string motion)
    {
        string name = _player.Character.Animations.ContainsKey(motion) ? motion : "stand";
        if (name == _motion)
        {
            return;
        }

        _motion = name;
        Restart();
    }

    internal override void Restart()
    {
        if (_player.Character.Animations.ContainsKey(_motion))
        {
            _player.Play(_motion);
        }
        else
        {
            _player.Stop();
        }
    }

    internal override void Advance(double dtSec, bool faceLeft)
    {
        _player.Update(dtSec);
        // The art faces right.
        _player.FacingRight = faceLeft;
        _surface.InvalidateVisual();
    }

    private SKRect Dest => new((float)Layout.Art.Left, (float)Layout.Art.Top, (float)Layout.Art.Right, (float)Layout.Art.Bottom);

    private double MeasureHeadTop()
    {
        using var bitmap = new SKBitmap((int)Math.Ceiling(Layout.Width), (int)Math.Ceiling(Layout.Height));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            _player.Draw(canvas, Dest);
        }

        // Only the columns over the feet: twin tails and ornaments at the sides are not the head.
        int half = (int)(Layout.Art.Width * 0.06);
        int from = Math.Max(0, (int)Layout.FootX - half);
        int to = Math.Min(bitmap.Width - 1, (int)Layout.FootX + half);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = from; x <= to; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 128)
                {
                    return y;
                }
            }
        }

        return Layout.Art.Y;
    }

    private sealed class Surface(RigBody body) : SkiaSurface
    {
        private bool _failed;

        protected override void OnPaint(SKCanvas canvas, float width, float height)
        {
            if (_failed)
            {
                return;
            }

            try
            {
                body._player.Draw(canvas, body.Dest);
            }
#pragma warning disable CA1031 // a motion with bad indexes must not end the app while it renders
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _failed = true;
                Core.Logging.AppLog.Write(Core.Logging.LogLevel.Warn, "desktop", "Rig did not draw: " + ex.GetType().Name + ".");
            }
        }
    }
}
