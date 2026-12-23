using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Contracts;
using AgentView.Core.Game;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;

namespace AgentView.Game.Tests;

/// <summary>Shared fixtures: default data, saves, fakes for the Core contracts and ingest batch builders.</summary>
internal static class Fx
{
    public const long Sec = 1_000;
    public const long Min = 60 * Sec;
    public const long Hour = 60 * Min;
    public const long T = 180 * Min;
    public const long G = 3 * Sec;
    public const long T0 = 1_700_000_000_000;

    private static readonly Lazy<GameData> DefaultData = new(() => GameDataLoader.Load(string.Empty).Data);

    /// <summary>The embedded default data (17 files).</summary>
    public static GameData Data => DefaultData.Value;

    /// <summary>A save after onboarding at T0 with the given roster (join order) and balance.</summary>
    public static SaveModel Save(long balance = 0, params string[] roster)
    {
        var save = new SaveModel { FirstRunMs = T0, LastGameDay = 1, Onboarded = true };
        save.Economy.Balance = balance;
        int seq = 1;
        foreach (string id in roster.Length == 0 ? new[] { "hatsune_miku" } : roster)
        {
            save.Roster.Add(new SaveRosterMember { CharId = id, JoinSeq = seq++, JoinedAt = T0, SkinId = "default" });
            save.Characters[id] = new SaveCharacterState { Mood = 50, Affection = 0, GResetSimMs = 0, Xp = 0 };
        }

        return save;
    }

    /// <summary>Paths whose APPDATA / LOCALAPPDATA / USERPROFILE all live under dir.</summary>
    public static Paths PathsIn(TempDirectory dir) => Paths.Resolve(name => name switch
    {
        "APPDATA" => dir.Combine("roaming"),
        "LOCALAPPDATA" => dir.Combine("local"),
        _ => dir.Combine("home"),
    });

    public static HookEvent Ev(string ev, string sid, long ts, string? aid = null, string? tool = null, string? cwd = null) =>
        new(ts, ev, sid, aid, tool, cwd, null, null);

    public static TokenDelta Delta(string sid, long ts, long total, string? aid = null, string? msgId = null) =>
        new(sid, aid, msgId ?? sid + "-" + ts, ts, total);

    public static TranscriptSignal Sig(SignalKind kind, string sid, long ts, string? aid = null) => new(sid, aid, ts, kind, null);

    /// <summary>Builds a batch; pollStart non-null attaches a TranscriptState snapshot whose LastIngestMs is pollStart.</summary>
    public static IngestBatch Batch(IEnumerable<HookEvent>? events = null, IEnumerable<TokenDelta>? deltas = null,
                                    IEnumerable<TranscriptSignal>? signals = null, long? pollStart = null,
                                    IReadOnlyDictionary<string, string>? cwdSeen = null,
                                    IReadOnlyDictionary<string, bool>? headless = null,
                                    IReadOnlyList<AskContent>? askContents = null, IReadOnlyList<ParseFault>? faults = null,
                                    IReadOnlyList<TranscriptStart>? starts = null, IReadOnlyList<AgentExit>? agentExits = null,
                                    bool eventPolled = false)
    {
        var scan = new ScanBatch(
            (deltas ?? Array.Empty<TokenDelta>()).ToList(),
            (signals ?? Array.Empty<TranscriptSignal>()).ToList(),
            cwdSeen ?? new Dictionary<string, string>(),
            headless ?? new Dictionary<string, bool>(),
            askContents, faults, starts);
        TranscriptState? after = pollStart is long p
            ? new TranscriptState(new Dictionary<string, FileCursor>(), new Dictionary<string, SeenIdEntry>(), p)
            : null;
        return new IngestBatch(scan, (events ?? Array.Empty<HookEvent>()).ToList(), null, after, agentExits, eventPolled);
    }

    /// <summary>Chronicle lines of a file as parsed JSON elements (empty when the file does not exist).</summary>
    public static List<JsonElement> Lines(string path)
    {
        if (!File.Exists(path))
        {
            return new List<JsonElement>();
        }

        return File.ReadAllLines(path)
            .Where(l => l.Length > 0)
            .Select(l => JsonDocument.Parse(l).RootElement.Clone())
            .ToList();
    }

    public static List<string> Types(string path) => Lines(path).Select(e => e.GetProperty("type").GetString()!).ToList();

    public static string Str(string key) => Data.Strings.Strings[key];
}

/// <summary>Engine with fakes and a temp directory; disposes the directory.</summary>
internal sealed class EngineRig : IDisposable
{
    private readonly TempDirectory _dir = new();

    public EngineRig(SaveModel save, GameData? data = null, int seed = 1)
    {
        Save = save;
        Paths = Fx.PathsIn(_dir);
        Engine = new Engine(data ?? Fx.Data, save, Paths, Events, Transcripts, Flusher, new Random(seed));
    }

    public SaveModel Save { get; }

    public Paths Paths { get; }

    public FakeEvents Events { get; } = new();

    public FakeTranscripts Transcripts { get; } = new();

    public FakeFlusher Flusher { get; } = new();

    public Engine Engine { get; }

    public string ChroniclePath => Paths.ChroniclePath;

    public List<string> ChronicleTypes() => Fx.Types(ChroniclePath);

    public void Dispose() => _dir.Dispose();
}

internal sealed class FakeEvents : IEventSource
{
    public EventCursor Cursor { get; set; } = new("events-2023-11-14.jsonl", 0, null, null);

    /// <summary>Events returned by ReplayAll (state-only replay before the saved cursor).</summary>
    public List<HookEvent> Replay { get; } = new();

    public IEnumerable<HookEvent> ReplayAll(EventCursor until) => Replay;

    public IReadOnlyList<HookEvent> Poll() => Array.Empty<HookEvent>();

    public int Prune(long nowMs, int retentionDays, EventCursor savedCursor) => 0;
}

internal sealed class FakeTranscripts : ITranscriptSource
{
    public ScanBatch Poll(long nowMs, bool fullWalk) =>
        new(Array.Empty<TokenDelta>(), Array.Empty<TranscriptSignal>(), new Dictionary<string, string>(), new Dictionary<string, bool>());

    public TranscriptState ExportState() =>
        new(new Dictionary<string, FileCursor>(), new Dictionary<string, SeenIdEntry>(), 0);
}

internal sealed class FakeFlusher : ISaveFlusher
{
    public int MarkDirtyCalls { get; private set; }

    public int FlushNowCalls { get; private set; }

    public void MarkDirty(long now) => MarkDirtyCalls++;

    public void FlushNow() => FlushNowCalls++;
}
