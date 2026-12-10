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
    private readonly ISet<string> _called;
    private bool _held;
    private long _landedUntil;
    private string? _timedKey;
    private long _timedUntil;
    private string? _socialKey;
    private bool _socialLeft;
    private long _socialUntil;
    private string? _wavingSid;
    private long _waveUntil;
    private bool _completing;
    private long _completeUntil;
    private string? _restAction;
    private long _restUntil;
    private long _nextMove;
    private double? _home;
    private bool _wentOut;

    public ActorBrain(DesktopConfig cfg, Random rng, ISet<string> calledSids)
    {
        _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        _called = calledSids ?? throw new ArgumentNullException(nameof(calledSids));
    }

    /// <summary>Idle with nothing on: it may greet or chat with a neighbour.</summary>
    public bool Resting { get; private set; }

    public void Pet(long monoMs) => Timed("pet", monoMs + _cfg.PetMs);

    public void Bonk(long monoMs) => Timed("bonk", monoMs + _cfg.BonkMs);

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
        if (input.Situation != Situation.Complete)
        {
            _completing = false;
        }

        if (input.Situation != Situation.Working)
        {
            _home = null;
            _nextMove = 0;
        }

        if (body.Mode is BodyMode.Held or BodyMode.Falling)
        {
            _held |= body.Mode == BodyMode.Held;
            _restAction = null;
            _home = null;
            return new BrainStep(Motion("carried"), body, bubble);
        }

        if (_held)
        {
            _held = false;
            _landedUntil = monoMs + _cfg.ReactMs;
        }

        if (_timedKey is not null && monoMs < _timedUntil)
        {
            return new BrainStep(Motion(_timedKey), Stop(body), bubble);
        }

        if (monoMs < _landedUntil)
        {
            return new BrainStep(Motion("landed"), Stop(body), bubble);
        }

        return input.Situation switch
        {
            Situation.Asking or Situation.Permission => Call(input, body, monoMs, bounds, callOffsetX, bubble),
            Situation.Working => Work(body, monoMs),
            Situation.Complete => Finish(body, monoMs, bounds),
            _ => Rest(body, monoMs, bounds),
        };
    }

    private static BodyState Stop(BodyState body) =>
        body.Mode == BodyMode.Walking ? body with { Mode = BodyMode.Standing, TargetX = null } : body;

    private string Motion(string key) => _cfg.Motions[key];

    private void Timed(string key, long until)
    {
        _timedKey = key;
        _timedUntil = until;
        _socialUntil = 0;
    }

    /// <summary>First call of a session: walk to the bottom centre and wave once; after that, repeat where it stands.</summary>
    private BrainStep Call(ActorInput input, BodyState body, long monoMs, DesktopBounds bounds, double offset, CallBubble bubble)
    {
        _restAction = null;
        string key = input.Situation == Situation.Asking ? "asking" : "permission";
        string sid = input.Sid ?? input.Key;
        if (_called.Contains(sid))
        {
            return new BrainStep(Motion(key), Stop(body), bubble);
        }

        if (_wavingSid == sid)
        {
            if (monoMs < _waveUntil)
            {
                return new BrainStep(Motion("wave"), Stop(body), bubble);
            }

            _called.Add(sid);
            return new BrainStep(Motion(key), Stop(body), bubble);
        }

        if (body.OnId != 0)
        {
            return new BrainStep(Motion("carried"), BodyPhysics.DropToFloor(body), bubble);
        }

        double target = Math.Clamp(((bounds.Left + bounds.Right) / 2) + offset, bounds.Left, bounds.Right);
        if (Math.Abs(body.X - target) > 0.5)
        {
            return new BrainStep(Motion("walk"), BodyPhysics.WalkTo(body, target), bubble);
        }

        _wavingSid = sid;
        _waveUntil = monoMs + _cfg.WaveMs;
        return new BrainStep(Motion("wave"), Stop(body), bubble);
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
            _completeUntil = monoMs + _cfg.CompleteMs;
        }

        return monoMs < _completeUntil
            ? new BrainStep(Motion("complete"), Stop(body), CallBubble.None)
            : Rest(body, monoMs, bounds);
    }

    private BrainStep Rest(BodyState body, long monoMs, DesktopBounds bounds)
    {
        Resting = true;
        if (_socialKey is not null && monoMs < _socialUntil)
        {
            _restAction = null;
            return new BrainStep(_socialKey, Stop(body) with { FacingLeft = _socialLeft }, CallBubble.None);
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
        int roll = _rng.Next(_cfg.Rest.Sum(r => r.Weight));
        foreach (DesktopRestAction r in _cfg.Rest)
        {
            roll -= r.Weight;
            if (roll < 0)
            {
                return r;
            }
        }

        return _cfg.Rest[0];
    }

    private long Between(IReadOnlyList<int> sec) => _rng.Next(sec[0], sec[1] + 1) * 1000L;
}
