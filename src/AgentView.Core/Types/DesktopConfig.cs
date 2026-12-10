using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>desktop.json (F23): sizes in DIP, speeds in DIP per second, times in ms unless the name says otherwise.</summary>
public sealed record DesktopConfig(
    int SchemaVersion, double DisplayHeight, double MarginRatio, int FramesPerSec, int SurfacePollMs,
    double WalkSpeed, double Gravity, double MaxFallSpeed, double CallSpacing, double TalkDistance,
    IReadOnlyList<int> MoveWhileWorkingSec, int CompleteMs, int ReactMs, int WaveMs, int PetMs, int BonkMs, int BubbleMs,
    int EffectFps, double EffectSize, double MarkSize,
    IReadOnlyDictionary<string, string> Motions, IReadOnlyList<DesktopRestAction> Rest);

/// <summary>One idle behaviour: the action (stand|walk|sit|sleep), its weight and how long it lasts [min, max] seconds.</summary>
public sealed record DesktopRestAction(string Action, int Weight, IReadOnlyList<int> Sec);
