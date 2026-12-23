using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentView.Core.Types;

/// <summary>behaviors.json (F23): what the desktop characters do while they rest, and how they react to each other.</summary>
public sealed record BehaviorsConfig(int SchemaVersion, IReadOnlyList<DesktopBehavior> Behaviors)
{
    /// <summary>The values for a character size in percent, like DesktopConfig.Sized.</summary>
    public BehaviorsConfig Sized(int percent)
    {
        double k = (percent <= 0 ? 100 : percent) / 100.0;
        return this with { Behaviors = Behaviors.Select(b => b with { Start = b.Start with { Within = b.Start.Within * k } }).ToList() };
    }
}

/// <summary>One behaviour: Steps one after another. With "partner" two characters do it together, otherwise one does it alone.</summary>
public sealed record DesktopBehavior(string Id, BehaviorStart Start, IReadOnlyList<BehaviorStep> Steps, string? With = null, BehaviorWhen? When = null)
{
    /// <summary>Picked by weight for a resting character.</summary>
    public bool Idle => Start.On is null && Start.EverySec is null;

    /// <summary>Set off by something another character goes on doing, not by an event.</summary>
    public bool Lasting => Start.On is "working" or "motion";

    /// <summary>One of open by weight.</summary>
    public static DesktopBehavior Pick(IReadOnlyList<DesktopBehavior> open, Random rng)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(rng);
        int roll = rng.Next(open.Sum(b => b.Start.Weight));
        return open.First(b => (roll -= b.Start.Weight) < 0);
    }
}

/// <summary>
/// What starts a behaviour: a weight alone, a timer [min, max] seconds, or another character. On is "finished" (its work is
/// done), "chatter" (a line of kind Of), "working", or "motion" (it plays the motion Of). Within is the largest distance in
/// DIP, on the same surface; without it any distance will do. CooldownSec is the pause before the same one sets it off again.
/// </summary>
public sealed record BehaviorStart(int Weight = 1, IReadOnlyList<int>? EverySec = null, string? On = null, string? Of = null,
    double? Within = null, int CooldownSec = 0);

/// <summary>Pose is "stand" or a posture of DesktopConfig.Transitions.</summary>
public sealed record BehaviorWhen(string Pose);

/// <summary>
/// One of: Motion for Ms or for Sec [min, max] seconds; with Times [min, max] for Ms that many times over; with While for
/// Ms again and again as long as what set the behaviour off goes on, and at most Times; Walk to a random spot for at most
/// Sec; Approach the other one up to this part of the display height, or Spacing further out for each place that is taken,
/// and turn to it; Face the other one.
/// </summary>
public sealed record BehaviorStep(string? Motion = null, int? Ms = null, IReadOnlyList<int>? Sec = null, bool While = false,
    bool Walk = false, double? Approach = null, double? Spacing = null, bool Face = false, IReadOnlyList<int>? Times = null);
