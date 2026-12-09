using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AgentView.Core.Contracts;
using AgentView.Core.Game;
using AgentView.Core.Io;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests.Tester;

/// <summary>
/// F15 from the runtime side (PolicyTests already scans src/**/*.cs as text): the types that carry ingest data into the engine
/// expose only the allowed metadata, and a whole session lifecycle driven through Engine leaves no cwd, folder name, session id
/// or tool name in the chronicle, the application log or the save (R12).
/// </summary>
public sealed class F15_PrivacyTests : IDisposable
{
    private const string Cwd = @"C:\Work\ZzSecretFolderQq";
    private const string Sid = "sid-zz-secret-1";
    private const string ToolName = "ZzToolNameQq";
    private const string MessageId = "msg-zz-1";
    private const long Min = 60_000;

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void IngestBoundaryRecords_ExposeOnlyAllowedMetadata_TA15_1()
    {
        // Allowed (SPEC F15): usage totals, turn boundaries, tool name, session and message ids, cwd, timestamp, parent link,
        // denial and interruption markers as key presence only, entrypoint as the headless flag, hook permission_mode and kind.
        AssertMembers(typeof(HookEvent), "Ts", "Ev", "Sid", "Aid", "Tool", "Cwd", "Pm", "Kind",
            "HostPid", "Ancestors", "AgentType", "SessionTitle", "BgSubagents");
        AssertMembers(typeof(TranscriptSignal), "Sid", "Aid", "Ts", "Kind", "Ref", "ToolName");
        AssertMembers(typeof(TokenDelta), "Sid", "Aid", "MsgId", "Ts", "Total");
        AssertMembers(typeof(ScanBatch), "Deltas", "Signals", "CwdSeen", "Headless", "AskContents", "Faults", "Starts");
        AssertMembers(typeof(IngestBatch), "Scan", "Events", "EventCursorAfter", "TranscriptAfter", "AgentExits", "EventPolled");
    }

    [Fact]
    public void DenialAndInterruptionSignals_AreKindsOnly_NoValueCarrier_TA15_2()
    {
        // The value of toolDenialKind or interruptedMessageId has no place to live: the signal kinds are plain enum members and
        // TranscriptSignal has no member named after a denial kind or an interrupted message id.
        string[] kinds = Enum.GetNames(typeof(SignalKind));
        Assert.Equal(new[] { "Activity", "AskOpen", "AskClose", "TurnEnd", "Interrupted", "Denied", "ToolOpen", "ToolClose" }, kinds);
        string[] names = typeof(TranscriptSignal).GetProperties().Select(p => p.Name).ToArray();
        Assert.DoesNotContain(names, n => n.Contains("Denial", StringComparison.OrdinalIgnoreCase)
                                         || n.Contains("Interrupted", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void HeadlessFlag_IsABoolPerSession_NotTheEntrypointText_TA15_1()
    {
        PropertyInfo headless = typeof(ScanBatch).GetProperty("Headless")!;
        Assert.Equal(typeof(IReadOnlyDictionary<string, bool>), headless.PropertyType);
    }

    [Fact]
    public void SessionLifecycle_ChronicleLogAndSave_HoldNoCwdFolderSessionIdOrToolName_TA15_1_R12()
    {
        Paths paths = TestSupport.PathsIn(_temp);
        var clock = new FakeClock(TestSupport.FixedWallMs, 0);
        AppLog.Init(paths.LogDir, clock);
        GameData data = TestSupport.Defaults();
        var save = new SaveModel();
        save.Settings.SortKey = data.Ui.DefaultSort;
        var store = new SaveStore(clock, new FileMover());
        Assert.Equal(LoadStatus.Fresh, store.Load(paths).Status);
        var engine = new Engine(data, save, paths, new EmptyEvents(), new EmptyTranscripts(), new NullFlusher(), new Random(1));
        long t0 = TestSupport.FixedWallMs;
        engine.CompleteOnboarding(t0);
        engine.Startup(t0);

        engine.Tick(t0, 0);
        engine.Ingest(Batch(
            events: new[]
            {
                new HookEvent(t0 + 1_000, "PermissionRequest", Sid, null, ToolName, Cwd, "default", null),
                new HookEvent(t0 + 2_000, "PostToolUse", Sid, null, ToolName, Cwd, "default", null),
            },
            deltas: new[] { new TokenDelta(Sid, null, MessageId, t0 + 2_000, 40_000) }));
        engine.Tick(t0 + 3_000, 3_000);
        engine.Ingest(Batch(events: new[] { new HookEvent(t0 + 4_000, "Stop", Sid, null, null, Cwd, "default", null) }));
        engine.Tick(t0 + 60_000, 60_000);
        engine.Tick(t0 + (5 * Min), 5 * Min);
        engine.Ingest(Batch(events: new[] { new HookEvent(t0 + (6 * Min), "SessionEnd", Sid, null, null, Cwd, "default", null) }));
        engine.Tick(t0 + (6 * Min) + 5_000, (6 * Min) + 5_000);
        Assert.True(store.Save(save));

        string chronicle = File.Exists(paths.ChroniclePath) ? File.ReadAllText(paths.ChroniclePath, Encoding.UTF8) : string.Empty;
        string log = Directory.Exists(paths.LogDir) ? string.Concat(Directory.EnumerateFiles(paths.LogDir).Select(File.ReadAllText)) : string.Empty;
        string saved = File.ReadAllText(paths.SavePath, Encoding.UTF8);
        Assert.NotEmpty(chronicle);
        Assert.NotEmpty(saved);

        // Chronicle and log: no cwd, folder name or tool name; the log has no session id either. The chronicle dedupe key
        // carries the session id (an allowed identifier, not session text).
        foreach ((string label, string text) in new[] { ("chronicle", chronicle), ("log", log) })
        {
            foreach (string secret in new[] { "ZzSecretFolderQq", @"C:\Work", ToolName, "tool_input", MessageId })
            {
                Assert.False(text.Contains(secret, StringComparison.OrdinalIgnoreCase), label + " contains " + secret);
            }
        }

        Assert.DoesNotContain(Sid, log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"sid\"", chronicle, StringComparison.Ordinal);

        // Save: the folder regular key (F2) is the only place the cwd text lives (session link cwd_key + folder_regulars); no
        // tool name, message id or tool_input anywhere.
        foreach (string secret in new[] { ToolName, MessageId, "tool_input" })
        {
            Assert.DoesNotContain(secret, saved, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(2, CountOf(saved, "zzsecretfolderqq"));
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        for (int i = text.IndexOf(part, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = text.IndexOf(part, i + part.Length, StringComparison.OrdinalIgnoreCase))
        {
            count++;
        }

        return count;
    }

    private static ScanBatch Scan(IReadOnlyList<TokenDelta> deltas) =>
        new(deltas, Array.Empty<TranscriptSignal>(), new Dictionary<string, string>(), new Dictionary<string, bool>());

    private static IngestBatch Batch(HookEvent[]? events = null, TokenDelta[]? deltas = null) =>
        new(Scan(deltas ?? Array.Empty<TokenDelta>()), events ?? Array.Empty<HookEvent>(), null, null);

    private static void AssertMembers(Type type, params string[] expected)
    {
        string[] actual = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.Name != "EqualityContract").Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected.OrderBy(n => n, StringComparer.Ordinal).ToArray(), actual);
    }

    private sealed class EmptyEvents : IEventSource
    {
        public EventCursor Cursor => new(null, 0, null, null);

        public IEnumerable<HookEvent> ReplayAll(EventCursor until) => Array.Empty<HookEvent>();

        public IReadOnlyList<HookEvent> Poll() => Array.Empty<HookEvent>();

        public int Prune(long nowMs, int retentionDays, EventCursor savedCursor) => 0;
    }

    private sealed class EmptyTranscripts : ITranscriptSource
    {
        public ScanBatch Poll(long nowMs, bool fullWalk) => Scan(Array.Empty<TokenDelta>());

        public TranscriptState ExportState() =>
            new(new Dictionary<string, FileCursor>(), new Dictionary<string, SeenIdEntry>(), 0);
    }

    private sealed class NullFlusher : ISaveFlusher
    {
        public void MarkDirty(long now)
        {
        }

        public void FlushNow()
        {
        }
    }
}
