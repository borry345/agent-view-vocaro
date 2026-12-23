using System;
using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>desktop.json (F23): sizes in DIP, speeds in DIP per second, times in ms unless the name says otherwise.</summary>
public sealed record DesktopConfig(
    int SchemaVersion, double DisplayHeight, double MarginRatio, int FramesPerSec, int SurfacePollMs,
    double WalkSpeed, double Gravity, double MaxFallSpeed, double CallSpacing, double TalkDistance,
    IReadOnlyList<int> MoveWhileWorkingSec, int WaveMs, int AttentionAfterMs, int PetMs, int BonkMs, int BubbleMs,
    IReadOnlyDictionary<string, int> EffectFps, IReadOnlyDictionary<string, string> MotionEffects, double EffectSize, double MarkSize,
    IReadOnlyDictionary<string, string> Motions, IReadOnlyList<DesktopRestAction> Rest, IReadOnlyList<int> SizeOptions,
    IReadOnlyDictionary<string, double> Sink, DesktopAnger Anger, DesktopHighfive Highfive,
    int EatMs, int ClapMs, int ClapInitMs, IReadOnlyList<DesktopTimedMotion> Completes, IReadOnlyDictionary<string, DesktopTransition> Transitions,
    IReadOnlyList<DesktopTimedMotion> Thanks, DesktopThrow Throw, IReadOnlyList<DesktopTimedMotion> EatAfter,
    IReadOnlyDictionary<string, IReadOnlyList<DesktopTimedMotion>> CompleteVariants, IReadOnlyList<DesktopTimedMotion> Splat, DesktopSob Sob, DesktopSulk Sulk)
{
    /// <summary>The values for a character size in percent (tray "캐릭터 크기"): everything measured against the body.</summary>
    public DesktopConfig Sized(int percent)
    {
        double k = (percent <= 0 ? 100 : percent) / 100.0;
        return this with
        {
            DisplayHeight = DisplayHeight * k,
            EffectSize = EffectSize * k,
            MarkSize = MarkSize * k,
            CallSpacing = CallSpacing * k,
            TalkDistance = TalkDistance * k,
            WalkSpeed = WalkSpeed * k,

            // Small ones fly further; SizeExponent says how strongly the size counts.
            Throw = Throw with { Power = Throw.Power * Math.Pow(k, -Throw.SizeExponent) },
        };
    }
}

/// <summary>A motion and how long it plays. SinkFrom names the motion whose Sink it starts at, moving to its own over Ms.</summary>
public sealed record DesktopTimedMotion(string Motion, int Ms, string? SinkFrom = null);

/// <summary>A posture (the motions played in it) and the motions between it and standing, Ms each way.</summary>
public sealed record DesktopTransition(IReadOnlyList<string> Motions, string Enter, string Exit, int Ms);

/// <summary>
/// A drag let go while moving: the hand's speed over the last WindowMs, ignored under MinSpeed and cut at MaxSpeed, times
/// Power (which shrinks with the size by SizeExponent). Bounce is what a wall or the ceiling gives back.
/// </summary>
public sealed record DesktopThrow(double MinSpeed, double MaxSpeed, double Power, double SizeExponent, double Bounce, int WindowMs);

/// <summary>Too many bonks: from the After-th one within ResetSec of each other, Chance of one of Motions.</summary>
public sealed record DesktopAnger(int After, double Chance, int ResetSec, IReadOnlyList<DesktopTimedMotion> Motions);

/// <summary>Caught in the air After times or more before it lands: Motions are the landing instead of Splat.</summary>
public sealed record DesktopSob(int After, IReadOnlyList<DesktopTimedMotion> Motions);

/// <summary>After anger or sobbing, for Sec: Face over the motions without a face of their own, and Motion for Ms at a click.</summary>
public sealed record DesktopSulk(int Sec, string Face, string Motion, int Ms);

/// <summary>Now and then two resting characters walk up to each other (Gap x display height apart) and highfive.</summary>
public sealed record DesktopHighfive(IReadOnlyList<int> EverySec, int Ms, double Gap);

/// <summary>
/// One idle behaviour: its motion key, weight and how long it lasts [min, max] seconds. While names the posture (a key of
/// Transitions) it is picked in only.
/// </summary>
public sealed record DesktopRestAction(string Action, int Weight, IReadOnlyList<int> Sec, string? While = null);
