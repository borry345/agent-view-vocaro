using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AgentView.App.Cards;
using AgentView.Core.Control;
using AgentView.Core.Desktop;
using AgentView.Core.Layout;
using AgentView.Core.Time;
using AgentView.Core.Types;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App.Desktop;

/// <summary>
/// F23: the characters on the desktop. Keeps one window per character of the cards, moves them on its own timer, and turns
/// clicks, drags and the right click menu into app actions.
/// </summary>
internal sealed class DesktopStage : IDisposable
{
    private readonly GameData _data;
    private readonly UiText _text;
    private readonly IClockSource _clock;
    private readonly string _assetsDir;
    private readonly IDesktopActions _actions;
    private readonly IDesktopEnvironment _env;
    private readonly Random _rng;
    private readonly Sounds _sounds;
    private readonly ActorEffects _effects;
    private readonly Dictionary<string, Actor> _actors = new(StringComparer.Ordinal);

    private BandModel? _model;
    private DispatcherTimer? _timer;
    private IReadOnlyList<Surface> _surfaces = Array.Empty<Surface>();
    private DesktopBounds _bounds = new(0, 0, 0, 0);
    private double _dpr = 1;
    private bool _hidden;
    private long _lastMono;
    private long _nextPoll;
    private ChatLine? _heard;
    private readonly List<(DesktopBehavior Behavior, Actor A, Actor B)> _meetings = new();
    private readonly Dictionary<string, long> _timers = new(StringComparer.Ordinal);
    private ContextMenu? _menu;

    internal DesktopStage(GameData data, UiText text, IClockSource clock, string assetsDir, IDesktopActions actions,
        IDesktopEnvironment env, Random rng, Sounds sounds)
    {
        _sounds = sounds;
        _effects = ActorEffects.Load(assetsDir);
        _data = data;
        _text = text;
        _clock = clock;
        _assetsDir = assetsDir;
        _actions = actions;
        _env = env;
        _rng = rng;
    }

    internal IReadOnlyList<string> ActorKeys => _actors.Keys.ToList();

    /// <summary>Settings "개발자 모드": the right click menu also lists every motion.</summary>
    internal Func<bool> DevMode { get; set; } = () => false;

    private bool Active => _timer is not null;

    private DesktopConfig Cfg => _data.Desktop;

    private IReadOnlyList<DesktopBehavior> Behaviors => _data.Behaviors.Behaviors;

    /// <summary>Off closes every window and stops the timer at once.</summary>
    internal void SetActive(bool on)
    {
        if (on == Active)
        {
            return;
        }

        if (on)
        {
            _lastMono = _clock.MonoMs();
            _nextPoll = 0;
            _hidden = false;
            _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, Cfg.FramesPerSec)) };
            _timer.Tick += (_, _) => Advance();
            _timer.Start();
            Poll();
            return;
        }

        _timer!.Stop();
        _timer = null;
        CloseMenu();
        foreach (Actor actor in _actors.Values)
        {
            actor.Window.Shut();
        }

        _actors.Clear();
        _model = null;
        _heard = null;
        _meetings.Clear();
        _timers.Clear();
    }

    public void Dispose() => SetActive(false);

    internal void Apply(BandModel model)
    {
        if (!Active)
        {
            return;
        }

        _model = model;
        var context = new CardContext(BarScope.Everyone, LabelSource.Title, new HashSet<string>(), false, 0, _data.Badges, null);
        IReadOnlyList<SessionCard> members = SessionCards.Build(model, _clock.WallMs(), _data.Ui.Layout, context).Members
            ?? Array.Empty<SessionCard>();
        IReadOnlyList<ActorInput> inputs = ActorRoster.From(members);

        foreach (string gone in _actors.Keys.Except(inputs.Select(i => i.Key)).ToList())
        {
            _actors[gone].Window.Shut();
            _actors.Remove(gone);
        }

        var finished = new HashSet<string>(StringComparer.Ordinal);
        foreach (ActorInput input in inputs)
        {
            if (input.Situation == Situation.Complete && _actors.TryGetValue(input.Key, out Actor? before)
                && before.Input.Situation != Situation.Complete)
            {
                finished.Add(input.Key);
            }

            string skin = model.Roster.FirstOrDefault(r => r.CharId == input.CharId)?.SkinId ?? "default";
            if (_actors.TryGetValue(input.Key, out Actor? actor))
            {
                actor.Input = input;
                if (actor.Skin == skin)
                {
                    continue;
                }

                actor.Window.Shut();
            }

            _actors[input.Key] = Create(input, skin, actor?.State);
        }

        if (finished.Count > 0)
        {
            React(_actors.Values.Where(a => a.Brain.Resting && !finished.Contains(a.Input.Key)),
                (b, other) => b.Start.On == "finished" && finished.Contains(other.Input.Key), _clock.MonoMs());
        }

        Chatter(model);
    }

    /// <summary>One timer step.</summary>
    internal void Advance()
    {
        if (!Active)
        {
            return;
        }

        long mono = _clock.MonoMs();
        double dt = Math.Clamp((mono - _lastMono) / 1000.0, 0, 0.1);
        _lastMono = mono;
        if (mono >= _nextPoll)
        {
            _nextPoll = mono + Cfg.SurfacePollMs;
            Poll();
        }

        if (_hidden)
        {
            return;
        }

        var physics = new PhysicsConfig(Cfg.Gravity * _dpr, Cfg.MaxFallSpeed * _dpr, Cfg.WalkSpeed * _dpr, Cfg.Throw.Bounce,
            Cfg.DisplayHeight * _dpr);
        List<string> callers = _actors.Values.Where(a => a.Input.Situation >= Situation.Asking).Select(a => a.Input.Key)
            .OrderBy(k => k, StringComparer.Ordinal).ToList();
        foreach (Actor actor in _actors.Values)
        {
            if (actor.Brain.Reacting && actor.Reaction is var (behavior, other, _) && behavior.Lasting
                && !(_actors.ContainsValue(other) && Doing(behavior, other)))
            {
                actor.Brain.CauseEnded();
            }
        }

        Together(mono);
        React(_actors.Values.Where(a => a.Brain.Free(mono)), Doing, mono);
        foreach (Actor actor in _actors.Values)
        {
            int place = callers.IndexOf(actor.Input.Key);
            double offset = place < 0 ? 0 : (place - ((callers.Count - 1) / 2.0)) * Cfg.CallSpacing * _dpr;
            if (!DevMode())
            {
                actor.Brain.Preview(null);
            }

            BrainStep step = actor.Brain.Tick(actor.Input, actor.State, mono, _bounds, offset);
            actor.State = BodyPhysics.Step(step.Body, _surfaces, _bounds, physics, dt);
            if (actor.Motion != step.Motion)
            {
                actor.Motion = step.Motion;
                actor.MotionFrom = mono;
            }
            else if (actor.Round != actor.Brain.Round)
            {
                actor.Body.Repeat();
            }

            actor.Round = actor.Brain.Round;
            actor.Body.Play(step.Motion);
            actor.Body.Face(actor.Brain.Sulking(mono) ? Cfg.Sulk.Face : null);
            actor.Body.Advance(dt, actor.State.FacingLeft);
            BubbleLine? line = actor.LineAt(mono);
            ImageSource? mark = line is not null ? null : step.Bubble switch
            {
                CallBubble.Question => _effects.Question,
                _ => null,
            };
            // The picture replaces the lettered bubble; a line or an emote replaces both until it is over.
            actor.Window.Bubble.Show(line, mark is null ? step.Bubble : CallBubble.None);
            actor.Window.ShowMark(mark, Cfg.MarkSize, mono / 1000.0);
            Effect(actor, mono);
            MotionEffect(actor, mono);
            bool angry = Cfg.Anger.Motions.Any(m => m.Motion == step.Motion);
            actor.Window.ShowBolts(_effects.Bolt,
                angry ? EffectTimeline.AngerBolts(step.Motion.StartsWith("angry", StringComparison.Ordinal), mono) : Array.Empty<int>(),
                Cfg.MarkSize, mono / 1000.0);
            actor.Window.Place(actor.State.X, actor.State.Y, _dpr);
        }
    }

    /// <summary>Behaviours of two on a timer, and the pairs on their way to each other.</summary>
    private void Together(long mono)
    {
        // One of them is gone or busy: the other one does not wait for it.
        CallOff(m => !m.A.Brain.Meeting || !m.B.Brain.Meeting || !_actors.ContainsValue(m.A) || !_actors.ContainsValue(m.B));
        foreach (var met in _meetings.Where(m => m.A.Brain.Waiting && m.B.Brain.Waiting).ToList())
        {
            met.A.Brain.Meet();
            met.B.Brain.Meet();
            _meetings.Remove(met);
        }

        foreach (DesktopBehavior b in Behaviors.Where(b => b.Start.EverySec is not null && _meetings.All(m => m.Behavior != b)))
        {
            if (!_timers.TryGetValue(b.Id, out long due))
            {
                due = mono + (_rng.Next(b.Start.EverySec![0], b.Start.EverySec[1] + 1) * 1000L);
                _timers[b.Id] = due;
            }

            if (mono < due)
            {
                continue;
            }

            var groups = _actors.Values.Where(v => v.Brain.Free(mono) && v.Brain.Fits(b) && OnGround(v))
                .GroupBy(v => v.State.OnId).Where(g => g.Count() > 1).ToList();
            if (groups.Count > 0)
            {
                List<Actor> two = groups[_rng.Next(groups.Count)].OrderBy(_ => _rng.Next()).Take(2).ToList();
                if (Place(two[0], two[1], b) is double x)
                {
                    Pair(b, two[0], two[1], x, mono);
                    _timers.Remove(b.Id);
                }
            }
        }
    }

    /// <summary>
    /// Two do a behaviour together. With an approach the mover walks to x beside the other one and both go on once they are there.
    /// </summary>
    private void Pair(DesktopBehavior behavior, Actor mover, Actor waiter, double x, long mono)
    {
        CallOff(m => m.A == mover || m.B == mover || m.A == waiter || m.B == waiter);
        bool left = waiter.State.X < x;
        Start(mover, behavior, waiter, x, left, mono);
        Start(waiter, behavior, mover, waiter.State.X, !left, mono);
        if (mover.Brain.Meeting)
        {
            _meetings.Add((behavior, mover, waiter));
        }
    }

    private void CallOff(Func<(DesktopBehavior Behavior, Actor A, Actor B), bool> which)
    {
        foreach (var meeting in _meetings.Where(which).ToList())
        {
            meeting.A.Brain.CallOff();
            meeting.B.Brain.CallOff();
            _meetings.Remove(meeting);
        }
    }

    /// <summary>
    /// Each of the characters does one of the behaviours the others set off, by weight, towards the nearest one that does.
    /// Sets tells whether a character is what starts a behaviour.
    /// </summary>
    private void React(IEnumerable<Actor> actors, Func<DesktopBehavior, Actor, bool> sets, long mono)
    {
        foreach (Actor actor in actors)
        {
            var open = new List<(DesktopBehavior Behavior, Actor Other, double X)>();
            // What it has just done long enough gives way to something else.
            DesktopBehavior? done = actor.Brain.Reacting && actor.Reaction is var (last, _, _) && last.Lasting ? last : null;
            foreach (DesktopBehavior b in Behaviors.Where(b => b.With is null && b != done && actor.Brain.Fits(b)))
            {
                if (Cause(actor, b, sets, mono) is { } cause && Place(actor, cause, b) is double place)
                {
                    open.Add((b, cause, place));
                }
            }

            if (open.Count == 0)
            {
                continue;
            }

            DesktopBehavior picked = DesktopBehavior.Pick(open.Select(o => o.Behavior).ToList(), _rng);
            (DesktopBehavior behavior, Actor other, double x) = open.First(o => o.Behavior == picked);
            Start(actor, behavior, other, x, other.State.X < x, mono);
            actor.Cooling[(behavior.Id, other.Input.Key)] = mono + (behavior.Start.CooldownSec * 1000L);
        }
    }

    /// <summary>What the others are doing just now. A worker on its little walk is left alone.</summary>
    private static bool Doing(DesktopBehavior behavior, Actor other) => behavior.Start.On switch
    {
        "working" => other.Input.Situation == Situation.Working && other.State.Mode == BodyMode.Standing,
        "motion" => other.Motion == behavior.Start.Of,
        _ => false,
    };

    private Actor? Cause(Actor actor, DesktopBehavior behavior, Func<DesktopBehavior, Actor, bool> sets, long mono) =>
        _actors.Values.Where(o => o != actor && sets(behavior, o) && Near(actor, o, behavior)
                && mono >= actor.Cooling.GetValueOrDefault((behavior.Id, o.Input.Key)))
            .MinBy(o => Math.Abs(o.State.X - actor.State.X));

    private bool Near(Actor actor, Actor other, DesktopBehavior behavior) =>
        behavior.Start.Within is not double within
        || (OnGround(actor) && OnGround(other) && actor.State.OnId == other.State.OnId
            && Math.Abs(actor.State.X - other.State.X) <= within * _dpr);

    private static bool OnGround(Actor actor) => actor.State.Mode is BodyMode.Standing or BodyMode.Walking;

    /// <summary>
    /// Where the approach of the behaviour leads: the free place closest to the other one, on the actor's own side first. Null
    /// when there is none on that stretch of ground. Without an approach it stays where it is.
    /// </summary>
    private double? Place(Actor actor, Actor other, DesktopBehavior behavior)
    {
        if (behavior.Steps[0] is not { Approach: double approach } step)
        {
            return actor.State.X;
        }

        double at = other.State.X;
        Surface? ground = _surfaces.FirstOrDefault(s => s.OwnerId == other.State.OnId && Math.Abs(s.Y - other.State.Y) <= 1 && at >= s.Left && at <= s.Right);
        if (ground is null || actor.State.X < ground.Left || actor.State.X > ground.Right)
        {
            return null;
        }

        double left = Math.Max(ground.Left, _bounds.Left);
        double right = Math.Min(ground.Right, _bounds.Right);
        double height = Cfg.DisplayHeight * _dpr;
        double room = ((step.Spacing ?? approach) * height) - 0.5;
        double side = actor.State.X < at ? -1 : 1;
        for (double away = approach * height; at - away >= left || at + away <= right; away += step.Spacing.Value * height)
        {
            foreach (double x in new[] { at + (side * away), at - (side * away) })
            {
                // Taken by whoever stands there or is on the way there.
                if (x >= left && x <= right && !_actors.Values.Any(a => a != actor && a != other && OnGround(a)
                    && a.State.OnId == other.State.OnId
                    && Math.Abs((a.Brain.Reacting && a.Reaction is var (_, _, place) ? place : a.State.X) - x) < room))
                {
                    return x;
                }
            }

            if (step.Spacing is null)
            {
                break;
            }
        }

        return null;
    }

    private static void Start(Actor actor, DesktopBehavior behavior, Actor other, double x, bool faceLeft, long mono)
    {
        actor.Reaction = (behavior, other, x);
        actor.Brain.Start(behavior, x, faceLeft, mono);
    }

    /// <summary>Shows a system notice in words over a character for the data bubble time.</summary>
    internal void Say(string key, string text) => Show(key, new[] { text }, emote: false);

    /// <summary>Shows emotes (names of emotes.json) over a character one after another, each for the data bubble time.</summary>
    internal void Emote(string key, IReadOnlyList<string> icons) => Show(key, icons.Select(Glyph), emote: true);

    private string Glyph(string icon) => _data.Emotes.Emotes[icon];

    /// <summary>The new bubbles replace what the character was showing or was about to show.</summary>
    private void Show(string key, IEnumerable<string> texts, bool emote)
    {
        if (_actors.TryGetValue(key, out Actor? actor))
        {
            long mono = _clock.MonoMs();
            actor.Lines.Clear();
            actor.Lines.AddRange(texts.Select((t, i) => new BubbleLine(t, emote, mono + ((long)i * Cfg.BubbleMs), mono + ((i + 1L) * Cfg.BubbleMs))));
            actor.Window.Bubble.Show(actor.LineAt(mono), CallBubble.None);
        }
    }

    internal void Press(string key, Point screenPx)
    {
        if (_actors.TryGetValue(key, out Actor? actor))
        {
            actor.PressAt = screenPx;
            actor.Dragging = false;
            actor.Trail.Clear();
            Track(actor, screenPx);
            actor.Grab = new Vector(actor.State.X - screenPx.X, actor.State.Y - screenPx.Y);
        }
    }

    internal void Move(string key, Point screenPx)
    {
        if (!_actors.TryGetValue(key, out Actor? actor) || actor.PressAt is not Point press)
        {
            return;
        }

        Track(actor, screenPx);
        actor.Dragging |= DragGesture.Exceeds(new PointD(press.X, press.Y), new PointD(screenPx.X, screenPx.Y),
            (_data.Ui.Drag?.Threshold ?? 6) * _dpr);
        if (actor.Dragging)
        {
            actor.State = BodyPhysics.Hold(actor.State, screenPx.X + actor.Grab.X, screenPx.Y + actor.Grab.Y);
            actor.Window.Place(actor.State.X, actor.State.Y, _dpr);
        }
    }

    internal void Lift(string key, Point screenPx)
    {
        if (!_actors.TryGetValue(key, out Actor? actor) || actor.PressAt is null)
        {
            return;
        }

        actor.PressAt = null;
        if (actor.Dragging)
        {
            actor.Dragging = false;
            Track(actor, screenPx);
            Vector v = ThrowSpeed(actor);
            actor.State = BodyPhysics.Release(actor.State, v.X, v.Y);
            return;
        }

        ActorInput input = actor.Input;
        if (input.Situation >= Situation.Asking && input.Sid is { } sid)
        {
            _actions.Reply(sid, input.CallAid, screenPx);
        }
        else if (actor.Brain.Sulking(_clock.MonoMs()))
        {
            actor.Brain.Pout(_clock.MonoMs());
        }
        else if (input.CharId is { } charId)
        {
            _actions.Talk(charId);
        }
    }

    /// <summary>Remembers where the pointer was over the last moments of a drag.</summary>
    private void Track(Actor actor, Point screenPx)
    {
        long now = _clock.MonoMs();
        actor.Trail.Add((now, screenPx));
        actor.Trail.RemoveAll(p => now - p.At > Cfg.Throw.WindowMs);
    }

    /// <summary>The speed (physical pixels per second) a released character flies off with; zero when the hand was still.</summary>
    private Vector ThrowSpeed(Actor actor)
    {
        (long At, Point Px) first = actor.Trail[0];
        (long At, Point Px) last = actor.Trail[^1];
        if (last.At <= first.At)
        {
            return default;
        }

        Vector v = (last.Px - first.Px) * (1000.0 / (last.At - first.At));
        double speed = v.Length / _dpr;
        if (speed < Cfg.Throw.MinSpeed)
        {
            return default;
        }

        return v * (Math.Min(speed, Cfg.Throw.MaxSpeed) / speed * Cfg.Throw.Power);
    }

    /// <summary>The right click menu of a character, or null when it has nothing to offer.</summary>
    internal ContextMenu? MenuFor(string key)
    {
        if (_model is null || !_actors.TryGetValue(key, out Actor? actor))
        {
            return null;
        }

        ActorInput input = actor.Input;
        CharacterView? ch = _model.Characters?.FirstOrDefault(c => c.CharId == input.CharId);
        bool calling = input.Situation >= Situation.Asking;
        var target = new MenuTarget(input.Sid is null ? CardKind.Idle : CardKind.Session, input.Sid, input.CharId, input.CharId is null,
            null, calling, false, input.HostPid, null, 0, input.CallAid);
        MenuSpec spec = MenuModel.Build(target, ch, new MenuContext(false, MenuSurface.Desktop, false));
        if (spec.Groups.Count == 0)
        {
            return null;
        }

        var menu = new ContextMenu();
        foreach (MenuGroup group in spec.Groups)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new Separator());
            }

            foreach (Core.Types.MenuItem item in group.Items)
            {
                string header = item.Id == "header" ? ch?.DisplayName ?? input.CharId ?? _text.Get("null.name") : _text.Get(item.LabelKey);
                var entry = new MenuItem { Header = header, Tag = item.Id, IsEnabled = item.Enabled && item.Selectable };
                entry.Click += (_, _) => Run(item.Id, key, entry);
                menu.Items.Add(entry);
            }
        }

        if (input.Sid is { } sid && SwapMenu.Build(_model, _text, sid, charId => _actions.Assign(sid, charId)) is { } swap)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(swap);
        }

        if (DevMode() && actor.Body.Motions.Count > 0)
        {
            var motions = new MenuItem { Header = _text.Get(UiKeys.MenuMotion), Tag = "motion" };
            motions.Items.Add(MotionEntry(key, null, _text.Get(UiKeys.MenuMotionAuto)));
            foreach (string motion in actor.Body.Motions)
            {
                motions.Items.Add(MotionEntry(key, motion, motion));
            }

            menu.Items.Add(new Separator());
            menu.Items.Add(motions);
        }

        return DarkMenu.Apply(menu);
    }

    private MenuItem MotionEntry(string key, string? motion, string header)
    {
        // A TextBlock keeps the underscore of a motion name from becoming an access key.
        var entry = new MenuItem { Header = new TextBlock { Text = header }, Tag = motion ?? string.Empty };
        entry.Click += (_, _) =>
        {
            if (_actors.TryGetValue(key, out Actor? actor))
            {
                actor.Brain.Preview(motion);

                // Picking the motion on screen plays it again from the start.
                actor.Body.Play(motion ?? "stand");
                actor.Body.Restart();
                actor.MotionFrom = _clock.MonoMs();
            }
        };
        return entry;
    }

    internal ActorWindow? WindowOf(string key) => _actors.TryGetValue(key, out Actor? a) ? a.Window : null;

    internal Point FootOf(string key) => new(_actors[key].State.X, _actors[key].State.Y);

    internal bool FacesLeft(string key) => _actors[key].State.FacingLeft;

    internal string? MotionOf(string key) => _actors.TryGetValue(key, out Actor? a) ? a.Motion : null;

    internal string? BubbleTextOf(string key) => _actors.TryGetValue(key, out Actor? a) ? a.Window.Bubble.Text : null;

    private void Run(string id, string key, MenuItem entry)
    {
        if (!_actors.TryGetValue(key, out Actor? actor))
        {
            return;
        }

        ActorInput input = actor.Input;
        switch (id)
        {
            case "reply" when input.Sid is { } sid:
                // The menu is already closing; the character's head is where the reply should open.
                _actions.Reply(sid, input.CallAid, new Point(actor.State.X, actor.State.Y - (Cfg.DisplayHeight * _dpr)));
                break;
            case "terminal" when input.HostPid is { } pid:
                _actions.OpenTerminal(pid);
                break;
            case "talk" when input.CharId is { } charId:
                _actions.Talk(charId);
                break;
            case "snack" when input.CharId is { } charId:
                if (_actions.Snack(charId))
                {
                    actor.Doing = null;
                    actor.Window.ShowEffect(null, Cfg.EffectSize, 0.5, 0.62);
                    actor.Brain.Eat(_clock.MonoMs());
                }

                break;
            case "pet" when input.CharId is { } charId:
                Perform(actor, "pet");
                _actions.Pet(charId);
                break;
            case "bonk":
                // Screen play only: nothing in the game changes.
                Perform(actor, "bonk");
                break;
        }
    }

    private void Perform(Actor actor, string action)
    {
        long mono = _clock.MonoMs();
        if (action == "pet")
        {
            actor.Brain.Pet(mono);
        }
        else
        {
            actor.Brain.Bonk(mono);
        }

        actor.Body.Play(Cfg.Motions[action]);
        actor.Body.Restart();
        actor.Doing = action;
        actor.DoingFrom = mono;
        actor.DoneSec = -1;
    }

    /// <summary>The hand or bat over the head, and its sound, in step with the rig motion.</summary>
    private void Effect(Actor actor, long mono)
    {
        if (actor.Doing is null)
        {
            return;
        }

        bool pet = actor.Doing == "pet";
        IReadOnlyList<ImageSource> frames = pet ? _effects.Pat : _effects.Bonk;
        double t = (mono - actor.DoingFrom) / 1000.0;
        double length = (pet ? Cfg.PetMs : Cfg.BonkMs) / 1000.0;
        bool over = t >= length || actor.State.Mode is BodyMode.Held or BodyMode.Falling;
        int? frame = over ? null : EffectTimeline.Frame(t, Cfg.EffectFps[actor.Doing], frames.Count, pet ? 4 : 1);
        // Anchors: where in the 64x64 picture the head is touched (palm under side, bat's impact star).
        actor.Window.ShowEffect(frame is { } i ? frames[i] : null, Cfg.EffectSize, pet ? 0.5 : 0.61, pet ? 0.62 : 0.55);
        if (over)
        {
            actor.Doing = null;
            return;
        }

        for (int n = EffectTimeline.Hits(pet ? EffectTimeline.PatSounds : EffectTimeline.BonkSounds, actor.DoneSec, t); n > 0; n--)
        {
            if (pet)
            {
                _sounds.Pat();
            }
            else
            {
                _sounds.Bonk();
            }
        }

        actor.DoneSec = t;
    }

    /// <summary>The glowstick or notes that belong to the motion on screen (data motion_effects).</summary>
    private void MotionEffect(Actor actor, long mono)
    {
        string? effect = Cfg.MotionEffects.GetValueOrDefault(actor.Motion!);
        double t = (mono - actor.MotionFrom) / 1000.0;

        IReadOnlyList<ImageSource> sticks = _effects.Glowstick;
        int? frame = effect == "glowstick" ? EffectTimeline.Loop(t, Cfg.EffectFps["glowstick"], sticks.Count) : null;
        actor.Window.ShowGlowstick(frame is { } i ? sticks[i] : null, Cfg.EffectSize);

        double size = Cfg.MarkSize * 0.6;
        double radius = actor.Window.HeadRadius;
        int colours = _effects.Notes.Count;
        actor.Window.ShowNotes(_effects.Notes, effect switch
        {
            "notes_pop" when colours > 0 => EffectTimeline.PopNotes(t, actor.Seed, colours, radius, size),
            "notes_float" when colours > 0 => EffectTimeline.FloatNotes(t, actor.Seed, colours, radius, size),
            _ => Array.Empty<NoteSpot>(),
        }, size);
    }

    private Actor Create(ActorInput input, string skin, BodyState? state)
    {
        ActorBody body = ActorBody.Load(_assetsDir, input.CharId, skin, input.CharId is null, Cfg);
        var window = new ActorWindow(body);
        state ??= new BodyState(_bounds.Left + (_rng.NextDouble() * (_bounds.Right - _bounds.Left)), _bounds.Bottom, BodyMode.Standing, 0, 0,
            _rng.Next(2) == 0, null, false);
        var actor = new Actor(input, skin, new ActorBrain(Cfg, _data.Behaviors, _rng), state, window, body);
        string key = input.Key;
        window.Pressed += p => Press(key, p);
        window.Moved += p => Move(key, p);
        window.Lifted += p => Lift(key, p);
        window.RightClicked += () => OpenMenu(key);
        if (!_hidden)
        {
            window.Show();
            window.Place(state.X, state.Y, _dpr);
        }

        return actor;
    }

    private void OpenMenu(string key)
    {
        CloseMenu();
        if (MenuFor(key) is not { } menu || WindowOf(key) is not { } window)
        {
            return;
        }

        // Without focus the menu would not close on an outside click.
        window.Activate();
        menu.PlacementTarget = window;
        menu.IsOpen = true;
        _menu = menu;
    }

    private void CloseMenu()
    {
        if (_menu is not null)
        {
            _menu.IsOpen = false;
            _menu = null;
        }
    }

    /// <summary>Screen facts: work area, scale, walkable surfaces and whether a fullscreen app is in front.</summary>
    private void Poll()
    {
        bool hide = _env.Fullscreen();
        if (hide != _hidden)
        {
            _hidden = hide;
            CloseMenu();
            foreach (Actor actor in _actors.Values)
            {
                if (hide)
                {
                    actor.Window.Hide();
                }
                else
                {
                    actor.Window.Show();
                }
            }
        }

        if (hide)
        {
            return;
        }

        _bounds = _env.Bounds();
        _dpr = _env.Dpr();
        // Room above a window top for the body and what is over its head (the "?" picture or two lines of text).
        double headroom = (Cfg.DisplayHeight + Cfg.MarkSize + 8) * _dpr;
        _surfaces = SurfaceMap.Build(_env.Windows(), _bounds, headroom, Cfg.DisplayHeight * 0.3 * _dpr);
    }

    /// <summary>
    /// A new chat (F10): the speaker shows its emote and then the partner its answer; two resting neighbours also do what the
    /// data has for it.
    /// </summary>
    private void Chatter(BandModel model)
    {
        ChatLine? chat = model.Chat;
        if (chat is null || ReferenceEquals(chat, _heard))
        {
            return;
        }

        _heard = chat;
        if (!_actors.TryGetValue(chat.CharA, out Actor? speaker))
        {
            return;
        }

        Emote(chat.CharA, new[] { chat.Icon });
        if (chat.CharB is not { } other || !_actors.TryGetValue(other, out Actor? listener))
        {
            return;
        }

        if (chat.Reply is { } reply)
        {
            long from = _clock.MonoMs() + Cfg.BubbleMs;
            listener.Lines.Add(new BubbleLine(Glyph(reply), true, from, from + Cfg.BubbleMs));
        }

        if (!speaker.Brain.Resting || !listener.Brain.Resting)
        {
            return;
        }

        List<DesktopBehavior> open = Behaviors.Where(b => b.Start.On == "chatter" && b.Start.Of == chat.Kind
            && speaker.Brain.Fits(b) && listener.Brain.Fits(b) && Near(speaker, listener, b)).ToList();
        if (open.Count > 0 && DesktopBehavior.Pick(open, _rng) is var behavior && Place(speaker, listener, behavior) is double x)
        {
            Pair(behavior, speaker, listener, x, _clock.MonoMs());
        }
    }

    private sealed class Actor(ActorInput input, string skin, ActorBrain brain, BodyState state, ActorWindow window, ActorBody body)
    {
        public ActorInput Input { get; set; } = input;

        public string Skin { get; } = skin;

        public ActorBrain Brain { get; } = brain;

        public BodyState State { get; set; } = state;

        public ActorWindow Window { get; } = window;

        public ActorBody Body { get; } = body;

        public string? Motion { get; set; }

        /// <summary>When the motion on screen started.</summary>
        public long MotionFrom { get; set; }

        /// <summary>The Round of the brain the motion on screen belongs to.</summary>
        public int Round { get; set; }

        /// <summary>The last behaviour with another character, that one and the place taken for it. It holds while the brain is Reacting.</summary>
        public (DesktopBehavior Behavior, Actor Other, double X)? Reaction { get; set; }

        /// <summary>Until when a behaviour (its id) is not set off again by another character (its key).</summary>
        public Dictionary<(string Behavior, string Other), long> Cooling { get; } = new();

        /// <summary>Makes the notes of each character differ from the others'.</summary>
        public int Seed { get; } = input.Key.GetHashCode(StringComparison.Ordinal);

        /// <summary>"pet" or "bonk" while its effect runs.</summary>
        public string? Doing { get; set; }

        public long DoingFrom { get; set; }

        public double DoneSec { get; set; }

        /// <summary>The bubble on screen and the ones to come.</summary>
        public List<BubbleLine> Lines { get; } = new();

        public Point? PressAt { get; set; }

        public Vector Grab { get; set; }

        public bool Dragging { get; set; }

        public List<(long At, Point Px)> Trail { get; } = new();

        /// <summary>The bubble to show now, or null. The one that started last drops those before it, and one that is over goes too.</summary>
        public BubbleLine? LineAt(long mono)
        {
            Lines.RemoveRange(0, Math.Max(0, Lines.FindLastIndex(l => l.From <= mono)));
            Lines.RemoveAll(l => l.Until <= mono);
            return Lines.Count > 0 && Lines[0].From <= mono ? Lines[0] : null;
        }
    }
}
