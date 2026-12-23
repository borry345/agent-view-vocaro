using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Desktop;

public enum CallBubble
{
    None,
    Question,
    Alert,
}

/// <summary>The animation to play, the body (the brain only asks it to walk or drop) and the call mark over the head.</summary>
public sealed record BrainStep(string Motion, BodyState Body, CallBubble Bubble);

/// <summary>F23 behaviour of one character. Time and randomness come from outside (R6).</summary>
public sealed class ActorBrain
{
    private readonly DesktopConfig _cfg;
    private readonly Random _rng;
    private bool _held;
    private bool _letGo;
    private int _catches;
    private string? _timedKey;
    private long _timedUntil;
    private string? _socialKey;
    private bool _socialLeft;
    private long _socialUntil;
    private long _waveUntil;
    private string? _callSid;
    private long? _arrivedAt;
    private bool _completing;
    private long _completeUntil;
    private string? _restAction;
    private long _restUntil;
    private long _nextMove;
    private double? _home;
    private bool _wentOut;
    private double? _meetX;
    private int _bonks;
    private long _lastBonk;
    private string? _anger;
    private long _angerUntil;
    private DesktopTransition? _pose;
    private string _between = string.Empty;
    private long _betweenUntil;
    private double? _pendingX;
    private string _completeMotion = string.Empty;
    private long _clapFrom;
    private long _clapUntil;
    private bool _clapSitting;
    private string? _preview;
    private string? _eatAfter;
    private long _eatAfterUntil;
    private string _thanks = string.Empty;
    private long _thanksUntil;
    private IReadOnlyList<DesktopTimedMotion>? _landing;
    private long _landingFrom;
    private long _sulkUntil;
    private long _poutUntil;

    public ActorBrain(DesktopConfig cfg, Random rng)
    {
        _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
    }

    /// <summary>Idle with nothing on: it may greet or chat with a neighbour.</summary>
    public bool Resting { get; private set; }

    /// <summary>On the way to (or waiting for) a highfive.</summary>
    public bool Meeting => _meetX is not null;

    /// <summary>After anger or sobbing: it goes on as usual with a sulky face until a pet, a snack or the data time.</summary>
    public bool Sulking(long monoMs) => monoMs < _sulkUntil;

    public void Pet(long monoMs)
    {
        Calm();
        Timed("pet", monoMs + _cfg.PetMs);
    }

    /// <summary>Developer mode: play this motion where it stands until null or the next call.</summary>
    public void Preview(string? motion) => _preview = motion;

    public void Eat(long monoMs)
    {
        Calm();
        Timed("snack", monoMs + _cfg.EatMs);

        // The eating motion stops with the hand at the mouth; an ending brings the character back to standing.
        DesktopTimedMotion after = _cfg.EatAfter[_rng.Next(_cfg.EatAfter.Count)];
        _eatAfter = after.Motion;
        _eatAfterUntil = monoMs + _cfg.EatMs + after.Ms;

        // A pleased motion follows the snack.
        DesktopTimedMotion thanks = _cfg.Thanks[_rng.Next(_cfg.Thanks.Count)];
        _thanks = thanks.Motion;
        _thanksUntil = _eatAfterUntil + thanks.Ms;
    }

    /// <summary>Applauds from where it is: only a resting character that is standing or sitting.</summary>
    public void Clap(long monoMs)
    {
        bool sitting = _pose is not null && _pose.Motions.Contains(Motion("sit"));
        if (Resting && (_pose is null || sitting))
        {
            _clapSitting = sitting;
            _clapFrom = monoMs;
            _clapUntil = monoMs + _cfg.ClapMs;
        }
    }

    public void Bonk(long monoMs)
    {
        DesktopAnger anger = _cfg.Anger;
        _bonks = _bonks > 0 && monoMs - _lastBonk <= anger.ResetSec * 1000L ? _bonks + 1 : 1;
        _lastBonk = monoMs;
        Timed("bonk", monoMs + _cfg.BonkMs);
        DesktopTimedMotion? angry = _bonks >= anger.After && _rng.NextDouble() < anger.Chance ? anger.Motions[_rng.Next(anger.Motions.Count)] : null;
        _anger = angry?.Motion;
        _angerUntil = monoMs + _cfg.BonkMs + (angry?.Ms ?? 0);
    }

    /// <summary>The answer to a click while sulking. It waits behind the reactions already running.</summary>
    public void Pout(long monoMs)
    {
        _meetX = null;
        _socialUntil = 0;
        _poutUntil = monoMs + _cfg.Sulk.Ms;
    }

    /// <summary>Walk to x and wait there for the other one; anything but resting calls it off.</summary>
    public void Meet(double x)
    {
        if (Resting)
        {
            _meetX = x;
        }
    }

    public void Highfive(bool faceLeft, long monoMs)
    {
        _meetX = null;
        _restAction = null;
        _socialKey = _cfg.Motions["highfive"];
        _socialLeft = faceLeft;
        _socialUntil = monoMs + _cfg.Highfive.Ms;
    }

    public void Social(string motion, bool faceLeft, long monoMs)
    {
        if (Resting)
        {
            _socialKey = motion;
            _socialLeft = faceLeft;
            _socialUntil = monoMs + _cfg.BubbleMs;
        }
    }

    public BrainStep Tick(ActorInput input, BodyState body, long monoMs, DesktopBounds bounds, double callOffsetX)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(bounds);
        CallBubble bubble = input.Situation switch
        {
            Situation.Asking => CallBubble.Question,
            Situation.Permission => CallBubble.Alert,
            _ => CallBubble.None,
        };
        Resting = false;
        if (input.Situation is not (Situation.Asking or Situation.Permission))
        {
            _callSid = null;
        }

        if (input.Situation != Situation.Complete)
        {
            _completing = false;
        }

        if (input.Situation != Situation.Working)
        {
            _home = null;
            _nextMove = 0;
        }

        if (input.Situation is not (Situation.Rest or Situation.Complete))
        {
            _meetX = null;
        }

        if (body.Mode is BodyMode.Held or BodyMode.Falling)
        {
            Interrupt();
            _meetX = null;
            bool held = body.Mode == BodyMode.Held;
            if (held && _letGo)
            {
                _catches++;
            }

            // From the hand until the landing; a fall of its own is neither.
            _held |= held;
            _letGo = _held && !held;
            _restAction = null;
            _home = null;
            _eatAfter = null;
            _landing = null;
            _poutUntil = 0;
            return new BrainStep(Motion(held || body.VelocityY < 0 ? "carried" : "falling"), body, bubble);
        }

        if (_held)
        {
            _landing = _catches >= _cfg.Sob.After ? _cfg.Sob.Motions : _cfg.Splat;
            _landingFrom = monoMs;
            _held = false;
            _letGo = false;
            _catches = 0;
        }

        if (_preview is not null)
        {
            // A waiting session matters more than looking at motions.
            if (bubble != CallBubble.None)
            {
                _preview = null;
            }
            else
            {
                Interrupt();
                return new BrainStep(_preview, Stop(body), bubble);
            }
        }

        if (_landing is not null)
        {
            long end = _landingFrom;
            foreach (DesktopTimedMotion part in _landing)
            {
                end += part.Ms;
                if (monoMs < end)
                {
                    Interrupt();
                    return new BrainStep(part.Motion, Stop(body), bubble);
                }
            }

            if (_landing == _cfg.Sob.Motions)
            {
                Sulk(end);
            }

            _landing = null;
        }

        if (_timedKey is not null && monoMs < _timedUntil)
        {
            Interrupt();
            return new BrainStep(Motion(_timedKey), Stop(body), bubble);
        }

        if (_eatAfter is not null && monoMs < _eatAfterUntil)
        {
            Interrupt();
            return new BrainStep(_eatAfter, Stop(body), bubble);
        }

        if (_anger is not null)
        {
            if (monoMs < _angerUntil)
            {
                Interrupt();
                return new BrainStep(_anger, Stop(body), bubble);
            }

            _anger = null;
            Sulk(_angerUntil);
        }

        if (monoMs < _poutUntil)
        {
            Interrupt();
            return new BrainStep(_cfg.Sulk.Motion, Stop(body), bubble);
        }

        if (monoMs < _betweenUntil)
        {
            return new BrainStep(_between, Stop(body), bubble);
        }

        if (_pendingX is double x)
        {
            _pendingX = null;
            body = BodyPhysics.WalkTo(body, x);
        }

        BrainStep step = monoMs < _thanksUntil && bubble == CallBubble.None
            ? new BrainStep(_thanks, Stop(body), bubble)
            : input.Situation switch
        {
            Situation.Asking or Situation.Permission => Call(input, body, monoMs, bounds, callOffsetX, bubble),
            Situation.Working => Work(body, monoMs),
            Situation.Complete => Finish(body, monoMs, bounds),
            _ => Rest(body, monoMs, bounds),
        };
        return ChangePose(step, monoMs);
    }

    /// <summary>Plays the way down or up before a motion of another posture; a walk asked for meanwhile starts afterwards.</summary>
    private BrainStep ChangePose(BrainStep step, long monoMs)
    {
        DesktopTransition? next = _cfg.Transitions.Values.FirstOrDefault(t => t.Motions.Contains(step.Motion));
        if (next == _pose)
        {
            return step;
        }

        DesktopTransition used = _pose ?? next!;
        _between = _pose is null ? used.Enter : used.Exit;
        _pose = _pose is null ? next : null;
        _betweenUntil = monoMs + used.Ms;
        _pendingX = step.Body.Mode == BodyMode.Walking ? step.Body.TargetX : null;

        // What is timed starts once the character is in place.
        if (_callSid is not null && _arrivedAt is null)
        {
            _waveUntil += used.Ms;
        }

        _completeUntil += used.Ms;
        _clapUntil += used.Ms;
        _thanksUntil += used.Ms;
        return step with { Motion = _between, Body = Stop(step.Body) };
    }

    /// <summary>A direct reaction starts at once, from any posture.</summary>
    private void Interrupt()
    {
        _pose = null;
        _betweenUntil = 0;
        _pendingX = null;
        _clapUntil = 0;
    }

    private static BodyState Stop(BodyState body) =>
        body.Mode == BodyMode.Walking ? body with { Mode = BodyMode.Standing, TargetX = null } : body;

    private string Motion(string key) => _cfg.Motions[key];

    private void Timed(string key, long until)
    {
        _meetX = null;
        _timedKey = key;
        _timedUntil = until;
        _eatAfter = null;
        _landing = null;
        _socialUntil = 0;
    }

    private void Sulk(long fromMs) => _sulkUntil = fromMs + (_cfg.Sulk.Sec * 1000L);

    /// <summary>Kindness ends the anger and the sulking.</summary>
    private void Calm()
    {
        _anger = null;
        _sulkUntil = 0;
        _poutUntil = 0;
    }

    /// <summary>
    /// Each call: wave once where it stands, walk to the bottom centre, show the call, and after a long wait ask for attention.
    /// Once it has arrived it stays where it is (also where the master drops it) until the call is answered.
    /// </summary>
    private BrainStep Call(ActorInput input, BodyState body, long monoMs, DesktopBounds bounds, double offset, CallBubble bubble)
    {
        _restAction = null;
        string sid = input.Sid ?? input.Key;
        if (_callSid != sid)
        {
            _callSid = sid;
            _arrivedAt = null;
            _waveUntil = monoMs + _cfg.WaveMs;
        }

        if (monoMs < _waveUntil)
        {
            return new BrainStep(Motion("wave"), Stop(body), bubble);
        }

        if (_arrivedAt is null)
        {
            if (body.OnId != 0)
            {
                return new BrainStep(Motion("falling"), BodyPhysics.DropToFloor(body), bubble);
            }

            double target = Math.Clamp(((bounds.Left + bounds.Right) / 2) + offset, bounds.Left, bounds.Right);
            if (Math.Abs(body.X - target) > 0.5)
            {
                return new BrainStep(Motion("walk"), BodyPhysics.WalkTo(body, target), bubble);
            }

            _arrivedAt = monoMs;
        }

        string key = input.Situation == Situation.Asking ? "asking" : "permission";
        string waiting = monoMs - _arrivedAt.Value < _cfg.AttentionAfterMs ? key : "attention";
        return new BrainStep(Motion(waiting), Stop(body), bubble);
    }

    private BrainStep Work(BodyState body, long monoMs)
    {
        _restAction = null;
        if (_nextMove == 0)
        {
            _nextMove = monoMs + Between(_cfg.MoveWhileWorkingSec);
            _home = null;
        }

        if (body.Mode == BodyMode.Walking)
        {
            return new BrainStep(Motion("walk"), body, CallBubble.None);
        }

        if (_home is double home)
        {
            if (!_wentOut)
            {
                _home = null;
                _nextMove = monoMs + Between(_cfg.MoveWhileWorkingSec);
            }
            else
            {
                _wentOut = false;
                return new BrainStep(Motion("walk"), BodyPhysics.WalkTo(body, home), CallBubble.None);
            }
        }
        else if (monoMs >= _nextMove)
        {
            _home = body.X;
            _wentOut = true;
            double offset = _rng.Next(2) == 0 ? -_cfg.CallSpacing : _cfg.CallSpacing;
            return new BrainStep(Motion("walk"), BodyPhysics.WalkTo(body, body.X + offset), CallBubble.None);
        }

        return new BrainStep(Motion("working"), body, CallBubble.None);
    }

    private BrainStep Finish(BodyState body, long monoMs, DesktopBounds bounds)
    {
        if (!_completing)
        {
            _completing = true;
            DesktopTimedMotion pick = _cfg.Completes[_rng.Next(_cfg.Completes.Count)];

            // The picked one or one of its variants, all alike.
            if (_cfg.CompleteVariants.TryGetValue(pick.Motion, out IReadOnlyList<DesktopTimedMotion>? variants)
                && _rng.Next(variants.Count + 1) is > 0 and int n)
            {
                pick = variants[n - 1];
            }

            _completeMotion = pick.Motion;
            _completeUntil = monoMs + pick.Ms;
        }

        return monoMs < _completeUntil
            ? new BrainStep(_completeMotion, Stop(body), CallBubble.None)
            : Rest(body, monoMs, bounds);
    }

    private BrainStep Rest(BodyState body, long monoMs, DesktopBounds bounds)
    {
        Resting = true;
        if (monoMs < _clapUntil)
        {
            string clap = (_clapSitting ? "clap_sit" : "clap_stand") + (monoMs - _clapFrom < _cfg.ClapInitMs ? "_init" : string.Empty);
            return new BrainStep(Motion(clap), Stop(body), CallBubble.None);
        }

        if (_socialKey is not null && monoMs < _socialUntil)
        {
            _restAction = null;
            return new BrainStep(_socialKey, Stop(body) with { FacingLeft = _socialLeft }, CallBubble.None);
        }

        if (_meetX is double meet)
        {
            _restAction = null;
            return Math.Abs(body.X - meet) > 0.5
                ? new BrainStep(Motion("walk"), BodyPhysics.WalkTo(body, meet), CallBubble.None)
                : new BrainStep(Motion("stand"), Stop(body), CallBubble.None);
        }

        // A walk that reached its end (or an edge) is over; the next idle action is picked right away.
        if (_restAction == "walk" && body.Mode != BodyMode.Walking)
        {
            _restAction = null;
        }

        if (_restAction is null || monoMs >= _restUntil)
        {
            DesktopRestAction pick = Pick();
            _restAction = pick.Action;
            _restUntil = monoMs + Between(pick.Sec);
            body = pick.Action == "walk"
                ? BodyPhysics.WalkTo(body, bounds.Left + (_rng.NextDouble() * (bounds.Right - bounds.Left)))
                : Stop(body);
        }

        return new BrainStep(Motion(_restAction), body, CallBubble.None);
    }

    private DesktopRestAction Pick()
    {
        List<DesktopRestAction> open = _cfg.Rest
            .Where(r => r.While is null || (_pose is not null && _pose == _cfg.Transitions[r.While])).ToList();
        int roll = _rng.Next(open.Sum(r => r.Weight));
        foreach (DesktopRestAction r in open)
        {
            roll -= r.Weight;
            if (roll < 0)
            {
                return r;
            }
        }

        return open[0];
    }

    private long Between(IReadOnlyList<int> sec) => _rng.Next(sec[0], sec[1] + 1) * 1000L;
}
