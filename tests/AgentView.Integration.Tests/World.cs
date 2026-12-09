using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.Ingest;
using AgentView.Save;
using AgentView.TestKit;

namespace AgentView.Integration.Tests;

/// <summary>
/// One running app over a Home, assembled in the TECH 5c order that App.xaml.cs uses (data -> SaveStore.Load -> ingest sources
/// -> SaveScheduler -> Engine -> CompleteOnboarding on first run -> Startup). A second World over the same Home is an app
/// restart. The UI thread is the test thread; the ingest worker, when used, is the real IngestWorker.
/// </summary>
internal sealed class World
{
    public const long Sec = 1_000;
    public const long Min = 60 * Sec;
    public const long Hour = 60 * Min;

    /// <summary>Upper bound for any wait on the ingest worker (signal based; never a fixed sleep).</summary>
    public static readonly TimeSpan WorkerTimeout = TimeSpan.FromSeconds(30);

    private readonly HashSet<string> _watched = new(StringComparer.Ordinal);
    private readonly long _monoOrigin;

    private World(Home home, GameData data, LoadResult loaded, SaveModel save, SaveStore store, FakeClock clock,
                  EventReader events, TranscriptScanner transcripts)
    {
        Home = home;
        Data = data;
        Loaded = loaded;
        Save = save;
        Store = store;
        Clock = clock;
        Events = events;
        Transcripts = transcripts;
        _monoOrigin = clock.Wall;
        Scheduler = new SaveScheduler(() => store.Save(save), clock, data.Timing.Save.DebounceSec * 1_000L,
                                      Math.Max(data.Timing.Save.DebounceSec, data.Timing.Save.MaxDelaySec) * 1_000L);
        Engine = new Engine(data, save, home.Paths, events, transcripts, Scheduler, new Random(1));
    }

    public Home Home { get; }

    public GameData Data { get; }

    /// <summary>Result of SaveStore.Load at start.</summary>
    public LoadResult Loaded { get; }

    public SaveModel Save { get; }

    public SaveStore Store { get; }

    public FakeClock Clock { get; }

    public EventReader Events { get; }

    public TranscriptScanner Transcripts { get; }

    public SaveScheduler Scheduler { get; }

    public Engine Engine { get; }

    /// <summary>Report of the last Startup or GateReopened.</summary>
    public CatchupReport? LastReport { get; private set; }

    /// <summary>
    /// First run (F16 onboarding finish, App.FinishOnboarding): fresh save, baseline cursors (EventReader.SeekEnd,
    /// TranscriptScanner.BaselineAll, last_ingest_ms = now), Engine, CompleteOnboarding, Startup.
    /// </summary>
    public static World FirstRun(Home home, long now)
    {
        GameData data = LoadData(home);
        var clock = new FakeClock(now, 0);
        var store = new SaveStore(clock, new FileMover());
        LoadResult loaded = store.Load(home.Paths);
        if (loaded.Status != LoadStatus.Fresh)
        {
            throw new InvalidOperationException("A first run expects a fresh save, got " + loaded.Status + ".");
        }

        var save = new SaveModel();
        save.Settings.SortKey = data.Ui.DefaultSort;
        save.Settings.Scale = data.Ui.DefaultScale;
        save.Settings.Overlay = data.Ui.OverlayDefault;

        var probe = new FileProbe();
        var events = new EventReader(home.Paths.EventsDir, new EventCursor(null, 0, null, null), probe);
        EventCursor eventCursor = events.SeekEnd();
        var seen = new SeenIds(new Dictionary<string, SeenIdEntry>(), now, now, data.Timing.Ingest.DedupeWindowDays);
        var transcripts = new TranscriptScanner(home.Paths.ProjectsDir, new Dictionary<string, FileCursor>(), seen, probe,
                                                data.Economy.Conversion.Weights);
        IReadOnlyDictionary<string, FileCursor> cursors = transcripts.BaselineAll();
        save.Ingest.TranscriptCursors = new Dictionary<string, FileCursor>(cursors, StringComparer.Ordinal);
        save.Ingest.EventCursor = eventCursor;
        save.Ingest.SeenIds = new Dictionary<string, SeenIdEntry>();
        save.Ingest.LastIngestMs = now;

        var world = new World(home, data, loaded, save, store, clock, events, transcripts);
        world.Engine.CompleteOnboarding(now);
        world.LastReport = world.Engine.Startup(now);
        world.Tick(now);
        return world;
    }

    /// <summary>App start over an existing save (App.StartRuntime): readers from save.ingest, Engine, Startup(now).</summary>
    public static World Restart(Home home, long now)
    {
        GameData data = LoadData(home);
        var clock = new FakeClock(now, 0);
        var store = new SaveStore(clock, new FileMover());
        LoadResult loaded = store.Load(home.Paths);
        SaveModel save = loaded.Save ?? throw new InvalidOperationException("Restart expects a save, got " + loaded.Status + ".");
        var probe = new FileProbe();
        var events = new EventReader(home.Paths.EventsDir, save.Ingest.EventCursor ?? new EventCursor(null, 0, null, null), probe);
        var seen = new SeenIds(save.Ingest.SeenIds, save.FirstRunMs, save.Ingest.LastIngestMs, data.Timing.Ingest.DedupeWindowDays);
        var transcripts = new TranscriptScanner(home.Paths.ProjectsDir, save.Ingest.TranscriptCursors, seen, probe,
                                                data.Economy.Conversion.Weights);
        var world = new World(home, data, loaded, save, store, clock, events, transcripts);
        world.LastReport = world.Engine.Startup(now);
        world.Tick(now);
        return world;
    }

    /// <summary>Game tick at wallMs (the monotonic value follows the wall clock from the world's start).</summary>
    public void Tick(long wallMs)
    {
        Clock.Wall = wallMs;
        Clock.Mono = wallMs - _monoOrigin;
        Engine.Tick(wallMs, Clock.Mono);
    }

    /// <summary>
    /// One synchronous ingest step at nowMs, shaped like IngestWorker.PollOnce (events, watch new sids, transcripts with a full
    /// walk, cursor snapshots) and applied with Engine.Ingest after a Tick. Used where no worker thread is wanted.
    /// </summary>
    public void Pump(long nowMs)
    {
        Tick(nowMs);
        IReadOnlyList<HookEvent> events = Events.Poll();
        foreach (HookEvent ev in events.Where(e => e.Sid.Length > 0))
        {
            if (_watched.Add(ev.Sid))
            {
                Transcripts.WatchSession(ev.Sid);
            }
        }

        ScanBatch scan = Transcripts.Poll(nowMs, fullWalk: true);
        Engine.Ingest(new IngestBatch(scan, events, Events.Cursor, Transcripts.ExportState()));
    }

    /// <summary>
    /// Feeds batches from a running worker into Engine.Ingest (the UI consumer loop) until done(Snapshot()) holds. Waits on the
    /// channel itself; gives up after WorkerTimeout with the last snapshot in the message.
    /// </summary>
    public BandModel ConsumeUntil(IngestWorker worker, Func<BandModel, bool> done)
    {
        ArgumentNullException.ThrowIfNull(worker);
        using var cts = new CancellationTokenSource(WorkerTimeout);
        BandModel model = Engine.Snapshot();
        while (!done(model))
        {
            IngestBatch batch;
            try
            {
                batch = worker.Reader.ReadAsync(cts.Token).AsTask().GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException("No matching snapshot within " + WorkerTimeout + "; sessions: "
                                           + string.Join(",", model.Sessions.Select(s => s.Sid + "=" + Shown(s))));
            }

            Engine.Ingest(batch);
            model = Engine.Snapshot();
        }

        return model;
    }

    /// <summary>Gate close at now (F17: the worker would be paused first).</summary>
    public void GateClosed(long now)
    {
        Tick(now);
        Engine.GateClosed(now);
    }

    /// <summary>Gate reopen catch-up at now.</summary>
    public CatchupReport GateReopened(long now)
    {
        Clock.Wall = now;
        LastReport = Engine.GateReopened(now);
        return LastReport;
    }

    /// <summary>Displayed state of a session's main unit (DisplayState ?? MainState).</summary>
    public static UnitState Shown(SessionView view) => view.DisplayState ?? view.MainState;

    private static GameData LoadData(Home home)
    {
        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(home.Paths.DataOverrideDir);
        if (issues.Count > 0)
        {
            throw new InvalidOperationException("Default data reported " + issues.Count + " issue(s).");
        }

        return data;
    }
}
