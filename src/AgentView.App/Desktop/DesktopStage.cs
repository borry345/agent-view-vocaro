using System;
using System.Collections.Generic;
using System.Globalization;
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
    private (Actor A, Actor B, double Ax, double Bx)? _pair;
    private long _nextHighfive;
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
        _pair = null;
        _nextHighfive = 0;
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

        // The others applaud a finished job.
        if (finished.Count > 0)
        {
            foreach (Actor other in _actors.Values.Where(a => !finished.Contains(a.Input.Key)))
            {
                other.Brain.Clap(_clock.MonoMs());
            }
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
            int place = callers.IndexOf(actor.Input.Key);
            double offset = place < 0 ? 0 : (place - ((callers.Count - 1) / 2.0)) * Cfg.CallSpacing * _dpr;
            if (!DevMode())
            {
                actor.Brain.Preview(null);
            }

            BrainStep step = actor.Brain.Tick(actor.Input, actor.State, mono, _bounds, offset);
            actor.State = BodyPhysics.Step(step.Body, _surfaces, _bounds, physics, dt);
            actor.Motion = step.Motion;
            actor.Body.Play(step.Motion);
            actor.Body.Advance(dt, actor.State.FacingLeft);
            if (actor.Line is not null && mono >= actor.LineUntil)
            {
                actor.Line = null;
            }

            ImageSource? mark = actor.Line is not null ? null : step.Bubble switch
            {
                CallBubble.Question => _effects.Question,
                _ => null,
            };
            // The picture replaces the lettered bubble; a spoken line replaces both until it fades.
            actor.Window.Bubble.Show(actor.Line, mark is null ? step.Bubble : CallBubble.None);
            actor.Window.ShowMark(mark, Cfg.MarkSize, mono / 1000.0);
            Effect(actor, mono);
            bool angry = Cfg.Anger.Motions.Contains(step.Motion);
            actor.Window.ShowBolts(_effects.Bolt,
                angry ? EffectTimeline.AngerBolts(step.Motion.StartsWith("angry", StringComparison.Ordinal), mono) : Array.Empty<int>(),
                Cfg.MarkSize, mono / 1000.0);
            actor.Window.Place(actor.State.X, actor.State.Y, _dpr);
        }

        Highfive(mono);
    }

    /// <summary>Now and then two resting characters on the same surface walk up to each other and highfive.</summary>
    private void Highfive(long mono)
    {
        if (_pair is var (a, b, ax, bx))
        {
            if (!_actors.ContainsValue(a) || !_actors.ContainsValue(b) || !a.Brain.Meeting || !b.Brain.Meeting)
            {
                _pair = null;
            }
            else if (Arrived(a, ax) && Arrived(b, bx))
            {
                a.Brain.Highfive(bx < ax, mono);
                b.Brain.Highfive(ax < bx, mono);
                _pair = null;
            }

            return;
        }

        if (_nextHighfive == 0)
        {
            _nextHighfive = mono + (_rng.Next(Cfg.Highfive.EverySec[0], Cfg.Highfive.EverySec[1] + 1) * 1000L);
        }

        if (mono < _nextHighfive)
        {
            return;
        }

        var pairs = _actors.Values.Where(v => v.Brain.Resting && v.State.Mode is BodyMode.Standing or BodyMode.Walking)
            .GroupBy(v => v.State.OnId).Where(g => g.Count() > 1).ToList();
        if (pairs.Count == 0)
        {
            return;
        }

        List<Actor> group = pairs[_rng.Next(pairs.Count)].OrderBy(_ => _rng.Next()).ToList();
        Actor mover = group[0];
        Actor waiter = group[1];
        double gap = Cfg.Highfive.Gap * Cfg.DisplayHeight * _dpr;
        double side = mover.State.X < waiter.State.X ? -1 : 1;
        double stay = waiter.State.X;
        double go = Math.Clamp(stay + (side * gap), _bounds.Left, _bounds.Right);
        mover.Brain.Meet(go);
        waiter.Brain.Meet(stay);
        _pair = (mover, waiter, go, stay);
        _nextHighfive = 0;
    }

    private static bool Arrived(Actor actor, double x) =>
        actor.State.Mode == BodyMode.Standing && Math.Abs(actor.State.X - x) <= 1;

    /// <summary>Shows a line over a character for the data bubble time.</summary>
    internal void Say(string key, string line)
    {
        if (_actors.TryGetValue(key, out Actor? actor))
        {
            actor.Line = line;
            actor.LineUntil = _clock.MonoMs() + Cfg.BubbleMs;
            actor.Window.Bubble.Show(line, CallBubble.None);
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
            input.Situation == Situation.Working ? UnitState.Working : null, calling, false, input.HostPid, null, 0, input.CallAid);
        bool favorite = input.CharId is not null && _model.FavoriteOrder.Contains(input.CharId);
        MenuSpec spec = MenuModel.Build(target, ch, new MenuContext(false, MenuSurface.Desktop, false, favorite));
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
                if (item.Id == "gift")
                {
                    AddGifts(entry, key);
                }
                else
                {
                    entry.Click += (_, _) => Run(item.Id, key);
                }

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

    /// <summary>The snacks in stock under "선물"; furniture waits for the dorm window (F9).</summary>
    private void AddGifts(MenuItem gift, string key)
    {
        foreach (ItemDef def in _data.Items.Items)
        {
            if (_model?.Items is { } stock && stock.TryGetValue(def.Id, out long count) && count > 0)
            {
                var entry = new MenuItem
                {
                    Header = _text.Format(UiKeys.MenuGiftItem, ("name", _text.Get(def.NameKey)), ("count", count.ToString(CultureInfo.InvariantCulture))),
                    Tag = def.Id,
                };
                entry.Click += (_, _) => Gift(key, def.Id);
                gift.Items.Add(entry);
            }
        }

        if (gift.Items.Count == 0)
        {
            gift.Items.Add(new MenuItem { Header = _text.Get(UiKeys.MenuGiftNone), IsEnabled = false });
        }
    }

    private void Gift(string key, string itemId)
    {
        if (_actors.TryGetValue(key, out Actor? actor) && actor.Input.CharId is { } charId && _actions.Gift(charId, itemId))
        {
            Eat(actor);
        }
    }

    private void Eat(Actor actor)
    {
        actor.Doing = null;
        actor.Window.ShowEffect(null, Cfg.EffectSize, 0.5, 0.62);
        actor.Brain.Eat(_clock.MonoMs());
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
            }
        };
        return entry;
    }

    internal ActorWindow? WindowOf(string key) => _actors.TryGetValue(key, out Actor? a) ? a.Window : null;

    internal Point FootOf(string key) => new(_actors[key].State.X, _actors[key].State.Y);

    internal string? MotionOf(string key) => _actors.TryGetValue(key, out Actor? a) ? a.Motion : null;

    internal string? BubbleTextOf(string key) => _actors.TryGetValue(key, out Actor? a) ? a.Window.Bubble.Text : null;

    private void Run(string id, string key)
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
                    Eat(actor);
                }

                break;
            case "cheer" when input.Sid is { } sid:
                if (_actions.Cheer(sid))
                {
                    actor.Brain.Cheer(_clock.MonoMs());
                }

                break;
            case "favorite" when input.CharId is { } charId:
                _actions.Favorite(charId);
                break;
            case "rename" when input.CharId is { } charId:
                _actions.Rename(charId);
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
        int? frame = over ? null : EffectTimeline.Frame(t, Cfg.EffectFps, frames.Count, pet ? 4 : 1);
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

    private Actor Create(ActorInput input, string skin, BodyState? state)
    {
        ActorBody body = ActorBody.Load(_assetsDir, input.CharId, skin, input.CharId is null, Cfg);
        var window = new ActorWindow(body);
        state ??= new BodyState(_bounds.Left + (_rng.NextDouble() * (_bounds.Right - _bounds.Left)), _bounds.Bottom, BodyMode.Standing, 0, 0,
            _rng.Next(2) == 0, null, false);
        var actor = new Actor(input, skin, new ActorBrain(Cfg, _rng), state, window, body);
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

    /// <summary>A new chatter line (F10) is said by its speaker; two resting neighbours also turn to each other.</summary>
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

        Say(chat.CharA, _text.Get(chat.TextKey));
        if (chat.CharB is not { } other || !_actors.TryGetValue(other, out Actor? listener)
            || !Cfg.Motions.TryGetValue(chat.Kind, out string? motion)
            || speaker.State.OnId != listener.State.OnId
            || Math.Abs(speaker.State.X - listener.State.X) > Cfg.TalkDistance * _dpr)
        {
            return;
        }

        if (speaker.Brain.Resting && listener.Brain.Resting)
        {
            long mono = _clock.MonoMs();
            bool otherIsLeft = listener.State.X < speaker.State.X;
            speaker.Brain.Social(motion, otherIsLeft, mono);
            listener.Brain.Social(motion, !otherIsLeft, mono);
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

        /// <summary>"pet" or "bonk" while its effect runs.</summary>
        public string? Doing { get; set; }

        public long DoingFrom { get; set; }

        public double DoneSec { get; set; }

        public string? Line { get; set; }

        public long LineUntil { get; set; }

        public Point? PressAt { get; set; }

        public Vector Grab { get; set; }

        public bool Dragging { get; set; }

        public List<(long At, Point Px)> Trail { get; } = new();
    }
}
