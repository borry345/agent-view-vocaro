using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using AgentView.App.Cards;
using AgentView.App.Dialogs;
using AgentView.Core.Game;
using AgentView.Core.Io;
using AgentView.Core.Logging;
using AgentView.Core.Time;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.Ingest;
using AgentView.Installer;
using AgentView.Save;

namespace AgentView.App;

/// <summary>
/// Entry point and assembler (TECH 5c start order): single instance -> paths -> clock and log -> data -> save -> onboarding
/// when needed -> hook gate (SelfTest before CheckStatus; after onboarding the status of the consent install's own SelfTest is
/// reused, so SelfTest runs once on that path) -> ingest sources and save scheduler -> Engine -> Startup catch-up
/// -> IngestWorker + UI consumer loop -> band -> 1 s DispatcherTimer. The UI draws Engine.Snapshot() and calls
/// Engine.Command() only; game rules stay in Core. ShutdownMode is OnExplicitShutdown: closing windows never ends the app.
/// </summary>
public partial class App : Application, Desktop.IDesktopActions
{
    /// <summary>Logger category of the UI (5c).</summary>
    internal const string LogCategory = "Ui";

    /// <summary>Command line switch that removes the app's hooks without opening any window (F16).</summary>
    internal const string UninstallHooksSwitch = "--uninstall-hooks";

    /// <summary>Development switch: comma-separated window names to open at startup (Debug builds only).</summary>
    internal const string DebugOpenVariable = "AGENTVIEW_DEBUG_OPEN";

    private static readonly TimeSpan SelfTestTimeout = TimeSpan.FromSeconds(3);

    private readonly SystemClock _clock = new();
    private SingleInstance? _single;
    private AskListener? _askListener;
    private Paths? _paths;
    private GameData? _data;
    private UiText? _text;
    private SaveStore? _store;
    private readonly Core.Issues.AppIssueBook _issues = new();
    private SaveModel? _save;
    private SpriteSheets? _sprites;
    private HookInstaller? _installer;
    private RunMode _mode;
    private EventReader? _eventReader;
    private TranscriptScanner? _scanner;
    private SaveScheduler? _scheduler;
    private Engine? _engine;
    private IngestWorker? _worker;
    private bool _workerStarted;
    private bool _gateOpen;
    private HookStatus _lastStatus = HookStatus.NotInstalled;
    private long _nextHookCheckMono;
    private DispatcherTimer? _tick;
    private TrayIcon? _tray;
    private Cards.CardBandWindow? _band;
    private Desktop.DesktopStage? _desktop;
    private Sounds? _sounds;
    private readonly Core.Desktop.SoundCues _cues = new();
    private OnboardingWindow? _onboarding;
    private InstallGuideWindow? _guide;
    private SettingsWindow? _settings;
    private ShopWindow? _shop;
    private bool _exiting;
    private bool _confirmingExit;
    private HookStatus? _onboardingInstallStatus;

    /// <summary>Loaded content data.</summary>
    internal GameData Data => _data ?? throw new InvalidOperationException("Data is not loaded yet.");

    /// <summary>String table access.</summary>
    internal UiText Text => _text ?? throw new InvalidOperationException("Strings are not loaded yet.");

    /// <summary>Sprite cache.</summary>
    internal SpriteSheets Sprites => _sprites ?? throw new InvalidOperationException("Sprites are not loaded yet.");

    /// <summary>User settings (save.settings, owned by the UI).</summary>
    internal SaveSettings Settings => (_save ?? throw new InvalidOperationException("Save is not loaded yet.")).Settings;

    /// <summary>The only clock of the UI.</summary>
    internal SystemClock Clock => _clock;

    /// <summary>True once Engine exists (after onboarding).</summary>
    internal bool IsRunning => _engine is not null;

    /// <summary>Last hook status seen by the gate.</summary>
    internal HookStatus LastHookStatus => _lastStatus;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if (e.Args.Any(a => string.Equals(a, UninstallHooksSwitch, StringComparison.OrdinalIgnoreCase)))
        {
            Shutdown(RunUninstallOnly());
            return;
        }

#if DEBUG
        string? preview = e.Args.FirstOrDefault(a => a.StartsWith(Cards.CardPreview.Switch, StringComparison.Ordinal));
        if (preview is not null)
        {
            Window window = Cards.CardPreview.Create(preview.EndsWith("=all", StringComparison.Ordinal));
            window.Closed += (_, _) => Shutdown(0);
            window.Show();
            return;
        }

#endif
        _single = SingleInstance.TryStart();
        if (_single is null)
        {
            Shutdown(0);
            return;
        }

        _single.ShowRequested += (_, _) => Dispatcher.BeginInvoke(new Action(ShowRequestedByOtherInstance));
        _paths = Paths.Resolve(Environment.GetEnvironmentVariable);
        _askListener = new AskListener(Core.Control.AskSummaries.PipeName(_paths.LocalAppDataDir),
            ask => Dispatcher.BeginInvoke(new Action(() => Asks.Put(ask))));
        AppLog.Init(_paths.LogDir, _clock);
        AppLog.Write(LogLevel.Info, LogCategory, "Startup.");
        SessionEnding += (_, _) => ExitApp();
        DispatcherUnhandledException += OnUnhandledException;

        IReadOnlyList<DataIssue> loadIssues;
        try
        {
            (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(_paths.DataOverrideDir);
            _data = data;
            loadIssues = issues;
        }
        catch (InvalidDataException ex)
        {
            AppLog.Write(LogLevel.Error, LogCategory, "Default data invalid: " + ex.Message);
            MessageBox.Show(UiKeys.ErrorDataDefaultInvalid, "agentview", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApp();
            return;
        }

        _text = new UiText(Data.Strings);
        AppLog.Write(LogLevel.Info, LogCategory, "Data loaded; user data issues: " + loadIssues.Count + ".");
        _tray = new TrayIcon(this);
        foreach (DataIssue di in loadIssues)
        {
            var args = new List<KeyValuePair<string, string>> { new("file", di.FileName), new("path", di.FirstErrorPath) };
            if (di.PeerFileName is not null)
            {
                args.Add(new("peer", di.PeerFileName));
            }

            _issues.Raise(Core.Issues.AppIssueKind.DataFile, di.PeerFileName is null ? IssueList.DataFileKey : IssueList.DataFilePeerKey,
                          args, _clock.WallMs());
        }

        _store = new SaveStore(_clock, new FileMover(), 100, Data.Ui.SaveDefaults);
        LoadResult loaded = _store.Load(_paths);
        AppLog.Write(LogLevel.Info, LogCategory, "Save load status: " + loaded.Status + ".");
        if (loaded.Status == LoadStatus.TooNew)
        {
            NoticeDialog.ShowModal(this, Text.Get(loaded.NoticeKey ?? SaveStore.NoticeTooNew));
            ExitApp();
            return;
        }

        // A first run is Fresh without a notice; only damaged files are an issue.
        if (loaded.NoticeKey is not null && loaded.Status is LoadStatus.Restored or LoadStatus.Fresh)
        {
            _issues.Raise(Core.Issues.AppIssueKind.SaveLoad,
                          loaded.Status == LoadStatus.Restored ? IssueList.SaveRestoredKey : IssueList.SaveFreshKey,
                          Array.Empty<KeyValuePair<string, string>>(), _clock.WallMs());
        }

        _save = loaded.Save ?? FreshSave();
        if (!AutoStart.Disabled)
        {
            // F18: the saved flag follows the real registry value read at startup.
            _save.Settings.Autostart = AutoStart.IsEnabled();
        }

        _sprites = new SpriteSheets(Path.Combine(AppContext.BaseDirectory, "assets"), Data);
        _sprites.Preload();
        _installer = new HookInstaller(_clock);
        _mode = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HookInstaller.DevHookDirVariable)) ? RunMode.Release : RunMode.Dev;
        AppLog.Write(LogLevel.Info, LogCategory, "Run mode: " + _mode + ".");

        if (!_save.Onboarded)
        {
            ShowOnboarding();
        }
        else
        {
            StartRuntime(onboardingNow: null);
        }
    }

    /// <summary>Unresolved app issues (R43): the HUD warning count.</summary>
    internal int UnresolvedIssues => _issues.UnresolvedCount;

    /// <summary>The issue ledger as info tab rows.</summary>
    internal IReadOnlyList<IssueRow> IssueRows() => IssueList.Rows(_issues.Items, Text, TimeZoneInfo.Local);

    /// <summary>Changes with every ledger change (the settings window redraws its list).</summary>
    internal long IssueVersion => _issues.Version;

    /// <summary>True while sessions older than the hook install are not seen (F16 info line).</summary>
    internal bool PreInstallHint => _engine?.Snapshot().HookSilence?.PreInstallHint ?? false;

    /// <summary>Runs OpenFolder, Retry or RestoreDefault of one issue (the hook actions belong to the settings window).
    /// False when nothing could be done.</summary>
    internal bool RunIssueAction(string id, Core.Issues.IssueAction action)
    {
        Core.Issues.AppIssue? issue = _issues.Items.FirstOrDefault(i => i.Id == id && !i.Resolved);
        if (issue is null)
        {
            return false;
        }

        long now = _clock.WallMs();
        switch (action)
        {
            case Core.Issues.IssueAction.OpenFolder:
                bool data = issue.Kind == Core.Issues.AppIssueKind.DataFile;
                if (!OpenFolder(data ? PathsOrThrow.DataOverrideDir : PathsOrThrow.AppDataDir))
                {
                    return false;
                }

                // A load problem is information only: the damaged files are already kept.
                if (issue.Kind == Core.Issues.AppIssueKind.SaveLoad)
                {
                    _issues.Resolve(id, now);
                }

                break;
            case Core.Issues.IssueAction.Retry:
                _scheduler?.FlushNow();
                if (_scheduler is null || _scheduler.LastSaveFailed)
                {
                    return false;
                }

                _issues.ResolveKind(Core.Issues.AppIssueKind.SaveWrite, now);
                break;
            case Core.Issues.IssueAction.RestoreDefault:
                string file = issue.SummaryArgs.First(a => a.Key == "file").Value;
                if (!IssueList.DisableUserFile(PathsOrThrow.DataOverrideDir, file, TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(now), TimeZoneInfo.Local).DateTime))
                {
                    return false;
                }

                foreach (Core.Issues.AppIssue same in _issues.Items.Where(i => i.Kind == Core.Issues.AppIssueKind.DataFile
                                                                             && i.SummaryArgs.Any(a => a.Key == "file" && a.Value == file)))
                {
                    _issues.Resolve(same.Id, now);
                }

                break;
            default:
                return false;
        }

        RefreshUi();
        return true;
    }

    /// <summary>Opens the log folder in Explorer (info tab).</summary>
    internal bool OpenLogFolder() => OpenFolder(PathsOrThrow.LogDir);

    // The path itself is never logged.
    private static bool OpenFolder(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            using System.Diagnostics.Process? process = System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Opening a folder failed: " + ex.GetType().Name + ".");
            return false;
        }
    }


    /// <summary>Current snapshot (Engine.Snapshot), or null before onboarding completes.</summary>
    internal BandModel? Snapshot() => _engine?.Snapshot();

    /// <summary>Runs one UI command through Engine.Command and refreshes the screen. Logs the kind and result key only.</summary>
    internal TxResult RunCommand(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_engine is null)
        {
            return new TxResult(false, "tx.invalid_target", 0);
        }

        TxResult result = _engine.Command(command);
        AppLog.Write(result.Ok ? LogLevel.Info : LogLevel.Warn, LogCategory,
                     "Command " + command.Kind + (result.Ok ? " ok." : " refused: " + result.ReasonKey + "."));
        RefreshUi();
        return result;
    }

    /// <summary>Engine.Preview of a command (TA5-1 button state); refused before the engine exists. Call only when a menu or
    /// window opens or on the 1 s refresh, never per frame.</summary>
    internal TxResult Preview(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return _engine is null ? new TxResult(false, "tx.invalid_target", 0) : _engine.Preview(command);
    }

    /// <summary>Text for a command result: the ReasonKey string, or the generic done text.</summary>
    internal string ResultText(TxResult result) => result.Ok ? Text.Get(UiKeys.CommonDone) : Text.Get(result.ReasonKey ?? "command.unknown");

    /// <summary>Applies a settings change (sort, autostart flag) and schedules a save.</summary>
    internal void ChangeSettings(Action<SaveSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        change(Settings);
        _scheduler?.MarkDirty(_clock.WallMs());
        _band?.ApplyScale();
        RefreshUi();
    }

    /// <summary>Tray "바탕화면에 내보내기" (F23).</summary>
    internal void ToggleDesktop() => ChangeSettings(s => s.ExportDesktop = !s.ExportDesktop);

    /// <summary>Tray "캐릭터 크기": the characters are made again in the new size.</summary>
    internal void SetDesktopSize(int percent)
    {
        _desktop?.Dispose();
        _desktop = null;
        ChangeSettings(s => s.DesktopSize = percent);
    }

    /// <summary>What each waiting permission request is about (memory only).</summary>
    internal Core.Control.AskSummaries Asks { get; } = new();

    internal bool DormShown => Data.Ui.ShopDormTab;

    internal IReadOnlyList<int> DesktopSizes => Data.Desktop.SizeOptions;

    /// <summary>Tray "효과음".</summary>
    internal void ToggleSound() => ChangeSettings(s => s.Sound = !s.Sound);

    /// <summary>Tucked cards as saved (F13 R38, F14 tucked).</summary>
    internal SaveTucked SavedTucked => (_save ?? throw new InvalidOperationException("Save is not loaded yet.")).Tucked;

    /// <summary>Stores the tucked set after it changed and schedules a save. No UI refresh: the band already redrew.</summary>
    internal void SaveTuck(SaveTucked tucked)
    {
        ArgumentNullException.ThrowIfNull(tucked);
        (_save ?? throw new InvalidOperationException("Save is not loaded yet.")).Tucked = tucked;
        _scheduler?.MarkDirty(_clock.WallMs());
    }

    /// <summary>Stores the band position after a drag (physical pixels on a named screen).</summary>
    internal void SaveBandPosition(BandPosition position)
    {
        Settings.BandPos = position;
        _scheduler?.MarkDirty(_clock.WallMs());
        AppLog.Write(LogLevel.Info, LogCategory, "Band moved.");
    }

    /// <summary>Installs the hooks after explicit consent (onboarding, guide or settings). Never called without a button press.</summary>
    internal (InstallResult Result, HookStatus Status) InstallHooks()
    {
        InstallResult result = Installer.Install(PathsOrThrow, _mode);
        AppLog.Write(result.Ok ? LogLevel.Info : LogLevel.Warn, LogCategory, result.Ok ? "Hooks installed." : "Hook install failed: " + result.ReasonKey + ".");
        HookStatus status = result.Ok ? SelfTestAndCheck() : Installer.CheckStatus(PathsOrThrow, _mode);
        if (result.Ok && _save is not null)
        {
            _save.Hook.InstalledAtMs = _clock.WallMs();
            _engine?.SetHookInstalledAt(_save.Hook.InstalledAtMs);
        }

        NoteHookStatus(status);
        if (_engine is null && result.Ok)
        {
            // Onboarding: FinishOnboarding hands this status (already SelfTest + CheckStatus) to StartRuntime.
            _onboardingInstallStatus = status;
        }

        if (_engine is not null && status == HookStatus.Ok && !_gateOpen)
        {
            ReopenGate();
        }

        return (result, status);
    }

    /// <summary>Removes the app's hooks (settings button). The gate then closes on the status check.</summary>
    internal InstallResult UninstallHooks()
    {
        InstallResult result = Installer.Uninstall(PathsOrThrow);
        AppLog.Write(result.Ok ? LogLevel.Info : LogLevel.Warn, LogCategory, result.Ok ? "Hooks removed." : "Hook removal failed: " + result.ReasonKey + ".");
        HookStatus status = Installer.CheckStatus(PathsOrThrow, _mode);
        NoteHookStatus(status);
        if (_gateOpen && status != HookStatus.Ok)
        {
            CloseGate(status);
        }

        return result;
    }

    /// <summary>Finishes onboarding (F16): baseline cursors -> Engine -> CompleteOnboarding -> gate -> Startup -> band.</summary>
    internal void FinishOnboarding()
    {
        if (_save is null || _engine is not null)
        {
            return;
        }

        long now = _clock.WallMs();
        var probe = new FileProbe();
        Paths paths = PathsOrThrow;
        _eventReader = new EventReader(paths.EventsDir, new EventCursor(null, 0, null, null), probe);
        EventCursor eventCursor = _eventReader.SeekEnd();
        var seen = new SeenIds(new Dictionary<string, SeenIdEntry>(), now, now, Data.Timing.Ingest.DedupeWindowDays);
        _scanner = new TranscriptScanner(paths.ProjectsDir, new Dictionary<string, FileCursor>(), seen, probe, Data.Economy.Conversion.Weights);
        IReadOnlyDictionary<string, FileCursor> cursors = _scanner.BaselineAll();
        _save.Ingest.TranscriptCursors = new Dictionary<string, FileCursor>(cursors, StringComparer.Ordinal);
        _save.Ingest.EventCursor = eventCursor;
        _save.Ingest.SeenIds = new Dictionary<string, SeenIdEntry>();
        _save.Ingest.LastIngestMs = now;
        AppLog.Write(LogLevel.Info, LogCategory, "Baseline recorded: transcript cursors " + cursors.Count + ".");
        _onboarding = null;
        HookStatus? known = _onboardingInstallStatus;
        _onboardingInstallStatus = null;
        StartRuntime(onboardingNow: now, knownStatus: known);
    }

    /// <summary>Shows the band (tray click, second instance) unless the hook gate is closed.</summary>
    internal void ShowBandFromTray()
    {
        if (_engine is null)
        {
            ShowOnboarding();
            return;
        }

        if (!_gateOpen)
        {
            ShowGuide(_lastStatus);
            return;
        }

        if (Settings.BandHidden)
        {
            ChangeSettings(s => s.BandHidden = false);
        }

        _band?.ShowBand();
        RefreshUi();
    }

    /// <summary>Tray "hide/show band" (the user-hidden exception of F13).</summary>
    internal void ToggleBandHidden()
    {
        if (_engine is null || !_gateOpen)
        {
            return;
        }

        bool hide = !Settings.BandHidden;
        ChangeSettings(s => s.BandHidden = hide);
        if (hide)
        {
            _band?.Hide();
        }
        else
        {
            _band?.ShowBand();
        }

        AppLog.Write(LogLevel.Info, LogCategory, hide ? "Band hidden by user." : "Band shown by user.");
        RefreshUi();
    }

    /// <summary>Opens (or focuses) the shop on tab.</summary>
    internal void OpenShop(ShopTab tab)
    {
        if (_engine is null)
        {
            return;
        }

        if (_shop is null || !_shop.IsLoaded)
        {
            _shop = new ShopWindow(this);
            _shop.Closed += (_, _) => _shop = null;
        }

        _shop.SelectTab(tab);
        _shop.Show();
        _shop.Activate();
    }

    /// <summary>Opens (or focuses) the settings window; about = start on the about tab.</summary>
    internal void OpenSettings(bool about)
    {
        if (_save is null)
        {
            return;
        }

        if (_settings is null || !_settings.IsLoaded)
        {
            _settings = new SettingsWindow(this);
            _settings.Closed += (_, _) => _settings = null;
        }

        _settings.SelectTab(about ? 2 : 0);
        _settings.Show();
        _settings.Activate();
    }

    /// <summary>Exit (tray, logoff): stop the worker, flush the save, remove the tray icon, shut down (5c).</summary>
    internal void ExitApp(bool userInitiated = false)
    {
        if (_exiting || (userInitiated && _confirmingExit))
        {
            return;
        }

        _confirmingExit = true;
        bool leave = ExitFlow.MayExit(userInitiated, _scheduler, ConfirmUnsavedExit);
        _confirmingExit = false;
        if (!leave || _exiting)
        {
            return;
        }

        _exiting = true;
        _tick?.Stop();
        _worker?.Stop();
        _scheduler?.FlushNow();
        _askListener?.Dispose();
        _desktop?.Dispose();
        _sounds?.Dispose();
        _tray?.Dispose();
        _single?.Dispose();
        AppLog.Write(LogLevel.Info, LogCategory, "Exit.");
        Shutdown(0);
    }

    private bool ConfirmUnsavedExit() => NoticeDialog.Confirm(this, Text.Get(UiKeys.ExitSaveFailedConfirm),
        Text.Get(UiKeys.ExitAnyway), Text.Get(UiKeys.CommonCancel));

    /// <summary>Re-reads the snapshot and updates band, and tray badge.</summary>
    internal void RefreshUi()
    {
        if (_engine is null || _exiting)
        {
            return;
        }

        BandModel model = _engine.Snapshot();
        bool hidden = _band is null || !_band.IsVisible;
        _tray?.SetBadge(TrayNotices.Badge(model, hidden, _issues.UnresolvedCount, Data.Ui));
        _settings?.RefreshIssues();
        _band?.Render(model);
        _shop?.Refresh();
        RefreshDesktop(model);
        PlayCues(model);
    }

    private Sounds AppSounds => _sounds ??= new Sounds(Path.Combine(AppContext.BaseDirectory, "assets"), () => Settings.Sound);

    /// <summary>Notification sounds for calls, finished turns and the user's own messages (also with the band hidden).</summary>
    private void PlayCues(BandModel model)
    {
        if (!_gateOpen)
        {
            return;
        }

        (bool received, bool sent) = _cues.Observe(model);
        if (received)
        {
            AppSounds.Received();
        }

        if (sent)
        {
            AppSounds.Sent();
        }
    }

    private void RefreshDesktop(BandModel model)
    {
        bool on = _gateOpen && Settings.ExportDesktop;
        if (on && _desktop is null)
        {
            _desktop = new Desktop.DesktopStage(Data with { Desktop = Data.Desktop.Sized(Settings.DesktopSize) }, Text, _clock, Path.Combine(AppContext.BaseDirectory, "assets"), this,
                new Desktop.SystemDesktop(), new Random(), AppSounds)
            {
                DevMode = () => Settings.DevMode,
            };
        }

        _desktop?.SetActive(on);
        _desktop?.Apply(model);
    }

    void Desktop.IDesktopActions.Talk(string charId) => Interact(new Command(CommandKinds.Talk, charId), charId);

    void Desktop.IDesktopActions.Pet(string charId) => Interact(new Command(CommandKinds.Pet, charId), charId);

    bool Desktop.IDesktopActions.Snack(string charId) =>
        Interact(new Command(CommandKinds.Snack, charId), charId)?.Kind is ReactionKind.Normal or ReactionKind.Like;

    bool Desktop.IDesktopActions.Gift(string charId, string itemId) =>
        Interact(new Command(CommandKinds.Gift, charId, itemId), charId)?.Kind is ReactionKind.Normal or ReactionKind.Like;

    bool Desktop.IDesktopActions.Cheer(string sid) =>
        Snapshot() is { } model && Core.Desktop.DesktopCommands.Cheer(model, sid) is { } cheer
        && model.Assignments.First(a => a.Sid == sid).CharId is { } charId
        && Interact(cheer, charId)?.Kind is ReactionKind.Normal;

    void Desktop.IDesktopActions.Favorite(string charId) => RunCommand(new Command(CommandKinds.Favorite, charId));

    void Desktop.IDesktopActions.Rename(string charId)
    {
        string current = Snapshot()?.Characters?.FirstOrDefault(c => c.CharId == charId)?.DisplayName ?? charId;
        string? name = RenameDialog.Ask(Text, current, typed =>
        {
            TxResult check = Preview(new Command(CommandKinds.Rename, charId, Text: typed));
            return check.Ok ? null : ResultText(check);
        });
        if (name is not null)
        {
            RunCommand(new Command(CommandKinds.Rename, charId, Text: name));
        }
    }

    void Desktop.IDesktopActions.Assign(string sid, string charId) => RunCommand(new Command(CommandKinds.Assign, charId, sid));

    void Desktop.IDesktopActions.Reply(string sid, string? aid, Point screenPx) => _band?.Reply(sid, aid, screenPx);

    void Desktop.IDesktopActions.OpenTerminal(int pid) => _band?.OpenTerminal(pid);

    /// <summary>Runs an interaction command and lets the character say the answer (or why not).</summary>
    private Reaction? Interact(Command command, string charId)
    {
        TxResult result = RunCommand(command);
        Reaction? reaction = result.Ok ? Snapshot()?.LastReaction : null;
        _desktop?.Say(charId, reaction is null ? ResultText(result) : Text.Get(reaction.LineKey));
        return reaction;
    }

    /// <summary>Hook status name for display (one literal UiKeys constant per R11 value).</summary>
    internal string StatusText(HookStatus status) => Text.Get(StatusKey(status));

    /// <summary>strings key of a hook status (R11).</summary>
    internal static string StatusKey(HookStatus status) => status switch
    {
        HookStatus.Ok => UiKeys.HookStatusOk,
        HookStatus.SettingsUnreadable => UiKeys.HookStatusSettingsUnreadable,
        HookStatus.Disabled => UiKeys.HookStatusDisabled,
        HookStatus.NotInstalled => UiKeys.HookStatusNotInstalled,
        HookStatus.Partial => UiKeys.HookStatusPartial,
        HookStatus.ExeMissing => UiKeys.HookStatusExeMissing,
        HookStatus.EventsDirUnwritable => UiKeys.HookStatusEventsDirUnwritable,
        _ => UiKeys.HookStatusSelftestFailed,
    };

    private Paths PathsOrThrow => _paths ?? throw new InvalidOperationException("Paths are not resolved yet.");

    private HookInstaller Installer => _installer ?? throw new InvalidOperationException("Installer is not created yet.");

    private int RunUninstallOnly()
    {
        Paths paths = Paths.Resolve(Environment.GetEnvironmentVariable);
        AppLog.Init(paths.LogDir, _clock);
        InstallResult result = new HookInstaller(_clock).Uninstall(paths);
        AppLog.Write(result.Ok ? LogLevel.Info : LogLevel.Warn, LogCategory,
                     result.Ok ? "Hooks removed from the command line." : "Command line hook removal failed: " + result.ReasonKey + ".");
        return result.Ok ? 0 : 1;
    }

    private SaveModel FreshSave()
    {
        var save = new SaveModel();
        save.Settings.SortKey = Data.Ui.DefaultSort;
        SaveDefaults defaults = Data.Ui.SaveDefaults;
        save.Settings.BarScope = defaults.BarScope;
        save.Settings.LabelSource = defaults.LabelSource;
        save.Settings.Tooltip = defaults.Tooltip;
        return save;
    }

    private void ShowOnboarding()
    {
        if (_onboarding is null)
        {
            _onboarding = new OnboardingWindow(this);
            _onboarding.Closed += (_, _) => _onboarding = null;
        }

        _onboarding.Show();
        _onboarding.Activate();
    }

    // knownStatus: the onboarding path passes the status from InstallHooks (which already ran SelfTest + CheckStatus) so the
    // hook exe is not started a second time; the normal start path passes null and runs SelfTest here as before.
    private void StartRuntime(long? onboardingNow, HookStatus? knownStatus = null)
    {
        SaveModel save = _save ?? throw new InvalidOperationException("Save is not loaded.");
        Paths paths = PathsOrThrow;
        HookStatus status = knownStatus ?? SelfTestAndCheck();
        if (_eventReader is null || _scanner is null)
        {
            var probe = new FileProbe();
            _eventReader = new EventReader(paths.EventsDir, save.Ingest.EventCursor ?? new EventCursor(null, 0, null, null), probe);
            var seen = new SeenIds(save.Ingest.SeenIds, save.FirstRunMs, save.Ingest.LastIngestMs, Data.Timing.Ingest.DedupeWindowDays);
            _scanner = new TranscriptScanner(paths.ProjectsDir, save.Ingest.TranscriptCursors, seen, probe, Data.Economy.Conversion.Weights);
        }

        _scheduler = new SaveScheduler(() => _store!.Save(save), _clock, Data.Timing.Save.DebounceSec * 1_000L,
                                       Math.Max(Data.Timing.Save.DebounceSec, Data.Timing.Save.MaxDelaySec) * 1_000L,
                                       retryMs: Data.Timing.Save.RetrySec * 1_000L);
        _engine = new Engine(Data, save, paths, _eventReader, _scanner, _scheduler, Random.Shared,
                             CharacterArt.Available(Path.Combine(AppContext.BaseDirectory, "assets"),
                                                    Data.Characters.Characters.Select(c => c.Id)),
                             capByDorm: Data.Ui.ShopDormTab);
        _engine.SetHookInstalledAt(save.Hook.InstalledAtMs > 0 ? save.Hook.InstalledAtMs : null);
        long now = onboardingNow ?? _clock.WallMs();
        if (onboardingNow is not null)
        {
            _engine.CompleteOnboarding(now);
        }

        _band = new Cards.CardBandWindow(this);
        _tray?.SetRunning(true);
        NoteHookStatus(status);
        if (status == HookStatus.Ok)
        {
            CatchupReport report = _engine.Startup(now);
            AppLog.Write(LogLevel.Info, LogCategory, "Startup catch-up: events " + report.EventsReplayed + ", sessions closed " + report.SessionsClosed + ".");
            StartWorker();
            _gateOpen = true;
            if (!save.Settings.BandHidden)
            {
                _band.ShowBand();
            }
        }
        else
        {
            _engine.GateClosed(now);
            _gateOpen = false;
            AppLog.Write(LogLevel.Warn, LogCategory, "Hook gate closed at startup: " + status + ".");
            ShowGuide(status);
        }

        _nextHookCheckMono = _clock.MonoMs() + (Data.Timing.Poll.HookStatusSec * 1_000L);
        _tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(Math.Max(1, Data.Timing.Poll.GameTickSec)) };
        _tick.Tick += (_, _) => OnGameTick();
        _tick.Start();
        RefreshUi();
#if DEBUG
        Dispatcher.BeginInvoke(new Action(DebugOpenWindows), DispatcherPriority.ApplicationIdle);
#endif
    }

#if DEBUG
    // Development only (README, not compiled into Release): AGENTVIEW_DEBUG_OPEN=settings,about,shop,guide,onboarding
    // opens those windows once at startup so a fake-home run exercises their construction and first layout. Each attempt is
    // logged as "Debug open: opened <name>." or with the exception type and message; rendering errors that happen later are
    // logged by the unhandled exception handler. Onboarding opens on page 1 only and installs nothing.
    private void DebugOpenWindows()
    {
        string? raw = Environment.GetEnvironmentVariable(DebugOpenVariable);
        if (string.IsNullOrWhiteSpace(raw) || _engine is null)
        {
            return;
        }

        foreach (string name in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                DebugOpen(name.ToLowerInvariant());
                AppLog.Write(LogLevel.Info, LogCategory, "Debug open: opened " + name + ".");
            }
            catch (Exception ex)
            {
                AppLog.Write(LogLevel.Error, LogCategory, "Debug open: " + name + " failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }

    private void DebugOpen(string name)
    {
        switch (name)
        {
            case "settings":
                OpenSettings(false);
                break;
            case "about":
                OpenSettings(true);
                break;
            case "shop":
                for (ShopTab tab = ShopTab.Furniture; tab >= ShopTab.Recruit; tab--)
                {
                    OpenShop(tab);
                }

                break;
            case "guide":
                ShowGuide(_lastStatus);
                break;
            case "onboarding":
                new OnboardingWindow(this).Show();
                break;
            default:
                throw new ArgumentException("Unknown window name.", nameof(name));
        }
    }
#endif

    private void StartWorker()
    {
        if (_workerStarted || _eventReader is null || _scanner is null)
        {
            return;
        }

        // 5c order: the worker is created after the catch-up (Startup, or the first GateReopened when the gate was closed at
        // startup), so its "last sent" event cursor is the one the catch-up left behind and no cursor-only batch follows.
        _worker = new IngestWorker(_eventReader, _scanner, _clock, Data.Timing, new AgentWatch(new ProcessProbe()));
        _worker.Start();
        _workerStarted = true;
        _ = ConsumeAsync(_worker.Reader);
    }

    // Single UI-side consumer (F17): continuations return to the UI thread through the WPF synchronization context.
    private async Task ConsumeAsync(ChannelReader<IngestBatch> reader)
    {
        try
        {
            await foreach (IngestBatch batch in reader.ReadAllAsync())
            {
                if (_exiting || _engine is null)
                {
                    continue;
                }

                try
                {
                    _engine.Ingest(batch);
                }
                catch (Exception ex)
                {
                    // CODING_GUIDE 4: one bad batch must not stop the consumer loop; it is logged and skipped.
                    AppLog.Write(LogLevel.Error, LogCategory, "Ingest batch failed: " + ex.Message);
                }

                RefreshUi();
            }
        }
        catch (ChannelClosedException ex)
        {
            AppLog.Write(LogLevel.Error, LogCategory, "Ingest consumer stopped: " + ex.Message);
        }
    }

    private void OnGameTick()
    {
        if (_engine is null || _scheduler is null || _exiting)
        {
            return;
        }

        long now = _clock.WallMs();
        long mono = _clock.MonoMs();
        _engine.Tick(now, mono);
        Core.Issues.AppIssueSync.HookSilence(_issues, _engine.Snapshot().HookSilence, now);
        if (_scheduler.LastSaveFailed)
        {
            _issues.Raise(Core.Issues.AppIssueKind.SaveWrite, "ui.issue.save_write", System.Array.Empty<KeyValuePair<string, string>>(), now);
        }
        else
        {
            _issues.ResolveKind(Core.Issues.AppIssueKind.SaveWrite, now);
        }

        if (_scheduler.Due(now))
        {
            _scheduler.FlushNow();
        }

        if (mono >= _nextHookCheckMono)
        {
            _nextHookCheckMono = mono + (Data.Timing.Poll.HookStatusSec * 1_000L);
            CheckGate();
        }

        RefreshUi();
    }

    private void CheckGate()
    {
        HookStatus status = Installer.CheckStatus(PathsOrThrow, _mode);
        if (!_gateOpen && status == HookStatus.SelftestFailed)
        {
            status = SelfTestAndCheck();
        }

        NoteHookStatus(status);
        if (_gateOpen && status != HookStatus.Ok)
        {
            CloseGate(status);
        }
        else if (!_gateOpen && status == HookStatus.Ok)
        {
            ReopenGate();
        }
    }

    // F17: pause (synchronous) -> GateClosed -> band hidden -> guide.
    private void CloseGate(HookStatus status)
    {
        if (!_gateOpen || _engine is null)
        {
            return;
        }

        _worker?.SetPaused(true);
        _engine.GateClosed(_clock.WallMs());
        _gateOpen = false;
        _band?.Hide();
        _desktop?.SetActive(false);
        AppLog.Write(LogLevel.Warn, LogCategory, "Hook gate closed: " + status + ".");
        ShowGuide(status);
    }

    // F17: GateReopened while the worker is still paused -> resume (or first start) -> band.
    private void ReopenGate()
    {
        if (_gateOpen || _engine is null)
        {
            return;
        }

        CatchupReport report = _engine.GateReopened(_clock.WallMs());
        if (_workerStarted)
        {
            _worker?.SetPaused(false);
        }
        else
        {
            StartWorker();
        }

        _gateOpen = true;
        _guide?.Close();
        _guide = null;
        AppLog.Write(LogLevel.Info, LogCategory, "Hook gate reopened: events " + report.EventsReplayed + ".");
        if (!Settings.BandHidden)
        {
            _band?.ShowBand();
        }

        RefreshUi();
    }

    private HookStatus SelfTestAndCheck()
    {
        Paths paths = PathsOrThrow;
        bool selfTest = Installer.SelfTest(paths, _mode, SelfTestTimeout);
        if (_save is not null)
        {
            _save.Hook.LastSelftestOk = selfTest;
        }

        HookStatus status = Installer.CheckStatus(paths, _mode);
        AppLog.Write(LogLevel.Info, LogCategory, "Hook self test " + (selfTest ? "passed" : "failed") + "; status " + status + ".");
        return status;
    }

    private void NoteHookStatus(HookStatus status)
    {
        _lastStatus = status;
        if (_save is not null)
        {
            bool installed = status is not HookStatus.NotInstalled and not HookStatus.SettingsUnreadable;
            if (_save.Hook.Installed != installed)
            {
                _save.Hook.Installed = installed;
                _scheduler?.MarkDirty(_clock.WallMs());
            }
        }

        Core.Issues.AppIssueSync.InstallCheck(_issues, HookInstaller.IsBroken(status), _clock.WallMs());
        _guide?.SetStatus(status);
        _settings?.SetHookStatus(status);
    }

    private void ShowGuide(HookStatus status)
    {
        if (_guide is null || !_guide.IsLoaded)
        {
            _guide = new InstallGuideWindow(this);
            _guide.Closed += (_, _) => _guide = null;
        }

        _guide.SetStatus(status);
        _guide.Show();
        _guide.Activate();
    }

    private void ShowRequestedByOtherInstance()
    {
        AppLog.Write(LogLevel.Info, LogCategory, "Show requested by a second instance.");
        ShowBandFromTray();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // CODING_GUIDE 4: log and keep running (the tray stays usable; state is unchanged by the failed handler).
        AppLog.Write(LogLevel.Error, LogCategory, "Unhandled UI exception: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
        e.Handled = true;
    }
}
