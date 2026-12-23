using System;
using System.Collections.Generic;
using System.Linq;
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
    private readonly Dictionary<string, double> _headTops = new();
    private string _motion = string.Empty;
    private readonly DesktopConfig _cfg;
    private double _sinkFrom;
    private double _sinkTo;
    private double _sinkSec;
    private double _sinkAge;
    private double _sunk;

    internal RigBody(ChibiCharacter character, DesktopConfig cfg)
    {
        _cfg = cfg;
        Layout = ActorLayout.For(character.CanvasWidth, character.CanvasHeight, character.Bones[0].PivotX, character.Bones[0].PivotY,
            cfg.DisplayHeight, cfg.MarginRatio);
        _player = new ChibiPlayer(character, Common);
        Play("stand");
        _surface = new Surface(this) { Width = Layout.Width, Height = Layout.Height };

        // Drawing once here also makes a broken character fail inside the loader's fallback instead of on screen.
        _headTop = MeasureHeadTop();

        // Every player starts its clock at zero, so all characters would blink and breathe at the same moments.
        _player.Update(Random.Shared.NextDouble() * 60);
    }

    /// <summary>The player's own time: blinking, breathing and hair sway follow it.</summary>
    internal double Clock => _player.Time;

    /// <summary>How far the current motion has played.</summary>
    internal double MotionTime => _player.AnimationTime;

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
        // Sitting and lying motions keep the body above the floor line; they are lowered onto the surface.
        // A motion between two postures (or up from a splat) lowers or raises it while it plays; the others are set at once.
        DesktopTransition? between = _cfg.Transitions.Values.FirstOrDefault(t => t.Enter == name || t.Exit == name);
        DesktopTimedMotion? up = _cfg.Splat.Concat(_cfg.Sob.Motions).FirstOrDefault(m => m.Motion == name && m.SinkFrom is not null);
        _sinkTo = SinkOf(between?.Enter == name ? between.Motions[0] : name);
        // Getting up starts from the posture itself, also when it was not on screen before.
        _sinkFrom = between?.Exit == name ? SinkOf(between.Motions[0]) : up is not null ? SinkOf(up.SinkFrom!) : Sunk;
        _sinkSec = (between?.Ms ?? up?.Ms ?? 0) / 1000.0;
        _sinkAge = 0;
        _sunk = between is null && up is null ? _sinkTo : _sinkFrom;
        Restart();
    }

    internal override IReadOnlyList<string> Motions => _player.Character.Animations.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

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

    internal override void Repeat()
    {
        if (_player.Character.Animations.TryGetValue(_motion, out ChibiAnimation? animation) && !animation.Loop)
        {
            Restart();
        }
    }

    internal override void Face(string? value)
    {
        ChibiCharacter character = _player.Character;

        // The player throws on an expression the rig does not have.
        bool put = value is not null && character.Swaps.TryGetValue("face", out var faces) && faces.ContainsKey(value)
            && !(character.Animations.TryGetValue(_motion, out ChibiAnimation? animation) && animation.Tracks.OfType<SwapTrack>().Any(IsFace));
        string? face = put ? value : null;
        if (face != FaceShown)
        {
            _player.SetSwap("face", face);
            FaceShown = face;
        }
    }

    /// <summary>The expression put over the current motion.</summary>
    internal string? FaceShown { get; private set; }

    private static bool IsFace(SwapTrack track) => track.Swap == "face" || track.Swap.StartsWith("face.", StringComparison.Ordinal);

    internal override void Advance(double dtSec, bool faceLeft)
    {
        _player.Update(dtSec);
        _sinkAge += dtSec;
        _sunk = _sinkAge >= _sinkSec ? _sinkTo : _sinkFrom + ((_sinkTo - _sinkFrom) * _sinkAge / _sinkSec);
        // The art faces right.
        _player.FacingRight = faceLeft;
        _surface.InvalidateVisual();
    }

    internal override double Sunk => _sunk;

    /// <summary>Measured once for each motion, where it is when first asked.</summary>
    internal override double HeadDrop
    {
        get
        {
            if (!_headTops.TryGetValue(_motion, out double top))
            {
                top = _headTops[_motion] = MeasureHeadTop();
            }

            return Sunk + top - _headTop;
        }
    }

    private double SinkOf(string motion) => _cfg.Sink.TryGetValue(motion, out double part) ? part * _cfg.DisplayHeight : 0;

    private SKRect Dest => new((float)Layout.Art.Left, (float)(Layout.Art.Top + Sunk), (float)Layout.Art.Right, (float)(Layout.Art.Bottom + Sunk));

    private double MeasureHeadTop()
    {
        using var bitmap = new SKBitmap((int)Math.Ceiling(Layout.Width), (int)Math.Ceiling(Layout.Height));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            _player.Draw(canvas, new SKRect((float)Layout.Art.Left, (float)Layout.Art.Top, (float)Layout.Art.Right, (float)Layout.Art.Bottom));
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
