using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Contracts;
using AgentView.Core.Game;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.TestKit;

namespace AgentView.App.Tests.Tester;

/// <summary>Tester G4 fixtures: an Engine over fake sources in a temp directory (public Core surface only).</summary>
internal static class G4
{
    public const long Sec = 1_000;
    public const long Min = 60 * Sec;
    public const long Hour = 60 * Min;
    public const long T0 = 1_700_000_000_000;

    /// <summary>Paths whose APPDATA / LOCALAPPDATA / USERPROFILE all live under dir (no real profile is touched).</summary>
    public static Paths PathsIn(TempDirectory dir) => Paths.Resolve(name => name switch
    {
        "APPDATA" => dir.Combine("roaming"),
        "LOCALAPPDATA" => dir.Combine("local"),
        _ => dir.Combine("home"),
    });

    /// <summary>A save after onboarding at T0 with the given roster (join order).</summary>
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

    public static HookEvent Ev(string ev, string sid, long ts, string? aid = null, string? tool = null, string? cwd = null) =>
        new(ts, ev, sid, aid, tool, cwd, null, null);

    public static IngestBatch Batch(IEnumerable<HookEvent>? events = null) =>
        new(new ScanBatch(new List<TokenDelta>(), new List<TranscriptSignal>(), new Dictionary<string, string>(), new Dictionary<string, bool>()),
            (events ?? Array.Empty<HookEvent>()).ToList(), null, null);

    public static List<JsonElement> Lines(string path)
    {
        if (!File.Exists(path))
        {
            return new List<JsonElement>();
        }

        // Torn tail lines are preserved by Chronicle and skipped here.
        var result = new List<JsonElement>();
        foreach (string l in File.ReadAllLines(path).Where(l => l.Length > 0))
        {
            try
            {
                result.Add(JsonDocument.Parse(l).RootElement.Clone());
            }
            catch (JsonException)
            {
            }
        }

        return result;
    }

    public static List<string> Types(string path) => Lines(path).Select(e => e.GetProperty("type").GetString()!).ToList();

    public static string Str(string key) => Fx.Defaults.Strings.Strings[key];
}

internal sealed class G4Rig : IDisposable
{
    private readonly TempDirectory _dir = new();

    public G4Rig(SaveModel save, GameData? data = null, int seed = 1, Paths? paths = null, G4Events? events = null)
    {
        Save = save;
        Paths = paths ?? G4.PathsIn(_dir);
        Events = events ?? new G4Events();
        Engine = new Engine(data ?? Fx.Defaults, save, Paths, Events, new G4Transcripts(), Flusher, new Random(seed));
    }

    public SaveModel Save { get; }

    public Paths Paths { get; }

    public G4Events Events { get; }

    public G4Flusher Flusher { get; } = new();

    public Engine Engine { get; }

    public string ChroniclePath => Paths.ChroniclePath;

    public List<string> ChronicleTypes() => G4.Types(ChroniclePath);

    public void Open(string sid, long ts, string cwd = @"C:\work\alpha") =>
        Engine.Ingest(G4.Batch(new[] { G4.Ev("UserPromptSubmit", sid, ts, cwd: cwd) }));

    public void Event(string ev, string sid, long ts, string? aid = null, string? tool = null) =>
        Engine.Ingest(G4.Batch(new[] { G4.Ev(ev, sid, ts, aid, tool) }));

    public TempDirectory Dir => _dir;

    public void Dispose() => _dir.Dispose();
}

internal sealed class G4Events : IEventSource
{
    public EventCursor Cursor { get; set; } = new("events-2023-11-14.jsonl", 0, null, null);

    public List<HookEvent> Replay { get; } = new();

    public List<HookEvent> Pending { get; } = new();

    public IEnumerable<HookEvent> ReplayAll(EventCursor until) => Replay;

    public IReadOnlyList<HookEvent> Poll()
    {
        var copy = Pending.ToList();
        Pending.Clear();
        return copy;
    }

    public int Prune(long nowMs, int retentionDays, EventCursor savedCursor) => 0;
}

internal sealed class G4Transcripts : ITranscriptSource
{
    public ScanBatch Poll(long nowMs, bool fullWalk) =>
        new(Array.Empty<TokenDelta>(), Array.Empty<TranscriptSignal>(), new Dictionary<string, string>(), new Dictionary<string, bool>());

    public TranscriptState ExportState() =>
        new(new Dictionary<string, FileCursor>(), new Dictionary<string, SeenIdEntry>(), 0);
}

internal sealed class G4Flusher : ISaveFlusher
{
    public void MarkDirty(long now)
    {
    }

    public void FlushNow()
    {
    }
}
