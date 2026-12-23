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
    private readonly IReadOnlyList<DesktopBehavior> _behaviors;
    private readonly Random _rng;
    private bool _held;
    private bool _letGo;
    private int _catches;
    private string? _timedKey;
    private long _timedUntil;
    private long _waveUntil;
    private string? _callSid;
    private long? _arrivedAt;
    private bool _completing;
    private long _completeUntil;
    private Run? _idle;
    private Run? _reaction;
    private long _nextMove;
    private double? _home;
    private bool _wentOut;
    private int _bonks;
    private long _lastBonk;
    private string? _anger;
    private long _angerUntil;
    private DesktopTransition? _pose;
    private string _between = string.Empty;
    private long _betweenUntil;
    private double? _pendingX;
    private string _completeMotion = string.Empty;
    private string? _preview;
    private string? _eatAfter;
    private long _eatAfterUntil;
    private string _thanks = string.Empty;
    private long _thanksUntil;
    private IReadOnlyList<DesktopTimedMotion>? _landing;
    private long _landingFrom;
    private long _sulkUntil;
    private long _poutUntil;

    public ActorBrain(DesktopConfig cfg, BehaviorsConfig behaviors, Random rng)
    {
        _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        _behaviors = (behaviors ?? throw new ArgumentNullException(nameof(behaviors))).Behaviors;
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
    }

    /// <summary>Nothing more important is on: a data behaviour may start.</summary>
    public bool Resting { get; private set; }

    /// <summary>On the way to, or waiting for, the partner of a behaviour.</summary>
    public bool Meeting => _reaction is { Met: false };

    /// <summary>In its place for the partner.</summary>
    public bool Waiting => _reaction is { Met: false, Arrived: true };

    /// <summary>A behaviour with another character is going on.</summary>
    public bool Reacting => _reaction is not null;

    /// <summary>Counts the timed motions begun or repeated, so that the same motion twice can be told from one that goes on.</summary>
    public int Round { get; private set; }

    /// <summary>Resting without a reaction to another character, or with one that ends now.</summary>
    public bool Free(long monoMs) => Resting && (_reaction is null || _reaction.Over(monoMs));

    /// <summary>Whether the behaviour can be done in the present posture.</summary>
    public bool Fits(DesktopBehavior behavior)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        return behavior.When is null || (behavior.When.Pose == "stand" ? _pose is null : _pose == _cfg.Transitions[behavior.When.Pose]);
    }

    /// <summary>
    /// A behaviour with another character, instead of the one going on. X is where its approach leads, faceLeft the side the
    /// other one is on then. Anything but resting calls it off.
    /// </summary>
    public void Start(DesktopBehavior behavior, double x, bool faceLeft, long monoMs) => _reaction = new Run(behavior, monoMs, x, faceLeft);

    /// <summary>What set the reaction off is over: a repeated motion ends with its present round, and one still on its way gives up.</summary>
    public void CauseEnded()
    {
        if (_reaction is not null)
        {
            _reaction.Ended = true;
            _reaction = _reaction.Steps[_reaction.Step].Approach is null ? _reaction : null;
        }
    }

    /// <summary>The partner does not come.</summary>
    public void CallOff()
    {
        if (Meeting)
        {
            _reaction = null;
        }
    }

    /// <summary>Both are in place: the behaviour goes on.</summary>
    public void Meet()
    {
        if (_reaction is not null)
        {
            _reaction.Met = true;
        }
    }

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
    public void Pout(long monoMs) => _poutUntil = monoMs + _cfg.Sulk.Ms;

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
            _reaction = null;
        }

        if (body.Mode is BodyMode.Held or BodyMode.Falling)
        {
            Interrupt();
            bool held = body.Mode == BodyMode.Held;
            if (held && _letGo)
            {
                _catches++;
            }

            // From the hand until the landing; a fall of its own is neither.
            _held |= held;
            _letGo = _held && !held;
            _idle = null;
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
        _thanksUntil += used.Ms;
        if (_reaction is not null)
        {
            _reaction.Until += used.Ms;
        }

        if (_idle is not null)
        {
            _idle.Until += used.Ms;
        }

        Resting = false;
        return step with { Motion = _between, Body = Stop(step.Body) };
    }

    /// <summary>A direct reaction starts at once, from any posture.</summary>
    private void Interrupt()
    {
        _pose = null;
        _betweenUntil = 0;
        _pendingX = null;
        _reaction = null;
    }

    private static BodyState Stop(BodyState body) =>
        body.Mode == BodyMode.Walking ? body with { Mode = BodyMode.Standing, TargetX = null } : body;

    private string Motion(string key) => _cfg.Motions[key];

    private void Timed(string key, long until)
    {
        _timedKey = key;
        _timedUntil = until;
        _eatAfter = null;
        _landing = null;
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
        _idle = null;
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
        _idle = null;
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

        if (monoMs < _completeUntil)
        {
            _reaction = null;
            return new BrainStep(_completeMotion, Stop(body), CallBubble.None);
        }

        return Rest(body, monoMs, bounds);
    }

    /// <summary>The reaction to another character if there is one, otherwise one idle behaviour after another.</summary>
    private BrainStep Rest(BodyState body, long monoMs, DesktopBounds bounds)
    {
        Resting = true;
        string? motion = _reaction is null ? null : Play(_reaction, ref body, monoMs, bounds);
        if (motion is null)
        {
            _reaction = null;
            while (_idle is null || (motion = Play(_idle, ref body, monoMs, bounds)) is null)
            {
                _idle = new Run(DesktopBehavior.Pick(_behaviors.Where(b => b.Idle && Fits(b)).ToList(), _rng), monoMs);
            }
        }

        return new BrainStep(motion, body, CallBubble.None);
    }

    /// <summary>The motion of the step the behaviour is at, or null when all of its steps are over.</summary>
    private string? Play(Run run, ref BodyState body, long monoMs, DesktopBounds bounds)
    {
        for (; run.Step < run.Steps.Count; run.Step++, run.Begun = false)
        {
            BehaviorStep step = run.Steps[run.Step];
            if (!run.Begun)
            {
                run.Begun = true;
                run.Until += step.Ms ?? (step.Sec is null ? 0 : Between(step.Sec));
                run.Left = step.Times is { } times ? _rng.Next(times[0], times[1] + 1) - 1 : step.While ? int.MaxValue : 0;
                if (step.Motion is not null)
                {
                    Round++;
                }
                else if (step.Walk)
                {
                    body = BodyPhysics.WalkTo(body, bounds.Left + (_rng.NextDouble() * (bounds.Right - bounds.Left)));
                }
                else if (step.Approach is not null)
                {
                    // What it was doing is over, also when nothing comes of the approach.
                    _idle = null;
                    body = Math.Abs(body.X - run.X) > 0.5 ? BodyPhysics.WalkTo(body, run.X) : Stop(body);
                }
            }

            if (step.Motion is not null)
            {
                if (run.Left > 0 && !(step.While && run.Ended) && monoMs >= run.Until)
                {
                    run.Until += step.Ms!.Value;
                    run.Left--;
                    Round++;
                }

                if (monoMs < run.Until)
                {
                    body = Stop(body);
                    return step.Motion;
                }

                continue;
            }

            // A walk that reached its end (or an edge) is over.
            if (body.Mode == BodyMode.Walking && (step.Approach is not null || (step.Walk && monoMs < run.Until)))
            {
                return Motion("walk");
            }

            if (step.Approach is not null && !run.Met)
            {
                run.Arrived = true;
                return Motion("stand");
            }

            if (!step.Walk)
            {
                // Turning to someone ends what it was doing; a reaction without it is done on the side.
                _idle = null;
                body = Stop(body) with { FacingLeft = run.FaceLeft };
            }

            run.Until = monoMs;
        }

        return null;
    }

    private long Between(IReadOnlyList<int> sec) => _rng.Next(sec[0], sec[1] + 1) * 1000L;

    /// <summary>A behaviour going on: the step it is at and until when.</summary>
    private sealed class Run(DesktopBehavior behavior, long fromMs, double x = 0, bool faceLeft = false)
    {
        public IReadOnlyList<BehaviorStep> Steps { get; } = behavior.Steps;

        public int Step { get; set; }

        public bool Begun { get; set; }

        public long Until { get; set; } = fromMs;

        public double X { get; } = x;

        public bool FaceLeft { get; } = faceLeft;

        /// <summary>Only an approach of two waits for the partner.</summary>
        public bool Met { get; set; } = behavior.With is null || behavior.Steps[0].Approach is null;

        public bool Arrived { get; set; }

        public bool Ended { get; set; }

        /// <summary>How often the motion of the step is still to be repeated.</summary>
        public int Left { get; set; }

        public bool Over(long monoMs) =>
            Begun && Step == Steps.Count - 1 && Steps[Step].Motion is not null && (Left == 0 || (Steps[Step].While && Ended)) && monoMs >= Until;
    }
}
