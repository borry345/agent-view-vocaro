using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class ChronicleTests
{
    private static readonly IReadOnlyDictionary<string, object> None = new Dictionary<string, object>();

    [Fact]
    public void Line_HasContractShape_TextFromTemplate()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Data, Fx.Save(), path);

        chronicle.Record(ChronicleType.Join, Fx.T0 + (12 * Fx.Hour), "hatsune_miku", None);

        JsonElement line = Fx.Lines(path).Single();
        Assert.Equal(new[] { "v", "ts", "day", "type", "char", "params", "text", "key" },
                     line.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, line.GetProperty("v").GetInt32());
        Assert.Equal(2, line.GetProperty("day").GetInt64());
        Assert.Equal("join", line.GetProperty("type").GetString());
        Assert.Equal("hatsune_miku", line.GetProperty("char").GetString());
        string expected = Fx.Str("chronicle.join").Replace("{char}", Fx.Str("char.hatsune_miku.name"), StringComparison.Ordinal);
        Assert.Equal(expected, line.GetProperty("text").GetString());
        Assert.Equal("hatsune_miku|join|" + (Fx.T0 + (12 * Fx.Hour)), line.GetProperty("key").GetString());
        Assert.Equal(expected, chronicle.Subtitles.Current);
    }

    [Fact]
    public void SevenAtOnce_QueueShowsFourPlusMore_LogHasSeven_TA11_1()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Data, Fx.Save(), path);

        for (int i = 0; i < 7; i++)
        {
            chronicle.Record(ChronicleType.FurnitureBuy, Fx.T0 + i, null, new Dictionary<string, object> { ["furniture"] = "sofa" });
        }

        IReadOnlyList<string> pending = chronicle.Subtitles.Pending;
        Assert.Equal(5, pending.Count);
        Assert.Equal(Fx.Str("subtitle.more").Replace("{count}", "3", StringComparison.Ordinal), pending[4]);
        Assert.Equal(7, Fx.Lines(path).Count);
        string sofa = Fx.Str("chronicle.furniture_buy").Replace("{furniture}", Fx.Str("furniture.sofa.name"), StringComparison.Ordinal);
        Assert.Equal(sofa, pending[0]);
    }

    [Fact]
    public void Subtitles_ShowForDisplaySecondsEach()
    {
        var queue = new SubtitleQueue(Fx.Data.Chronicle.Subtitle, Fx.Data.Strings);
        queue.Enqueue("a");
        queue.Enqueue("b");

        queue.Tick(1_000);
        Assert.Equal("a", queue.Current);
        queue.Tick(4_999);
        Assert.Equal("a", queue.Current);
        queue.Tick(5_000);
        Assert.Equal("b", queue.Current);
        queue.Tick(9_000);
        Assert.Null(queue.Current);
    }

    [Fact]
    public void Rotation_RenamesOldFile_NothingDeleted_TA11_3()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        GameData data = Fx.Data with { Chronicle = Fx.Data.Chronicle with { RotateBytes = 600 } };
        var chronicle = new Chronicle(data, Fx.Save(), path);

        for (int i = 0; i < 10; i++)
        {
            chronicle.Record(ChronicleType.Recruit, Fx.T0 + (i * Fx.Sec), "kagamine_rin", None);
        }

        string[] rotated = Directory.GetFiles(dir.Path, "chronicle-*.jsonl");
        Assert.NotEmpty(rotated);
        Assert.Contains(rotated, f => Path.GetFileName(f).StartsWith("chronicle-20231114-", StringComparison.Ordinal));
        int total = rotated.Sum(f => Fx.Lines(f).Count) + Fx.Lines(path).Count;
        Assert.Equal(10, total);
        Assert.True(new FileInfo(path).Length <= 600);
    }

    [Fact]
    public void SameKeyTwice_SecondIgnored_AlsoAfterRestart_NoCwdInLine_TA11_4()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var parameters = new Dictionary<string, object> { [Chronicle.ParamSid] = "sid-1" };
        var first = new Chronicle(Fx.Data, Fx.Save(), path);

        first.Record(ChronicleType.SessionStart, Fx.T0, "hatsune_miku", parameters);
        first.Record(ChronicleType.SessionStart, Fx.T0, "hatsune_miku", parameters);
        Assert.Single(Fx.Lines(path));
        Assert.Single(first.Subtitles.Pending);

        var second = new Chronicle(Fx.Data, Fx.Save(), path);
        second.Record(ChronicleType.SessionStart, Fx.T0, "hatsune_miku", parameters);
        Assert.Single(Fx.Lines(path));
        Assert.Empty(second.Subtitles.Pending);

        JsonElement line = Fx.Lines(path).Single();
        Assert.Equal("sid-1|session_start|" + Fx.T0, line.GetProperty("key").GetString());
        Assert.Empty(line.GetProperty("params").EnumerateObject());
        string raw = File.ReadAllText(path);
        Assert.DoesNotContain("\\\\", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("cwd", raw, StringComparison.Ordinal);
    }

    [Fact]
    public void Rename_RendersOldAndNewName_ParamsHaveNoName()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Data, Fx.Save(), path);

        chronicle.Record(ChronicleType.Rename, Fx.T0, "hatsune_miku",
                         new Dictionary<string, object> { [Chronicle.ParamCharName] = "Old", [Chronicle.ParamName] = "New" });

        JsonElement line = Fx.Lines(path).Single();
        string expected = Fx.Str("chronicle.rename").Replace("{char}", "Old", StringComparison.Ordinal).Replace("{name}", "New", StringComparison.Ordinal);
        Assert.Equal(expected, line.GetProperty("text").GetString());
        Assert.Empty(line.GetProperty("params").EnumerateObject());
    }

    [Fact]
    public void Numbers_GoToParams_AndText()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Data, Fx.Save(), path);

        chronicle.Record(ChronicleType.AbsenceSummary, Fx.T0, null,
                         new Dictionary<string, object> { ["count"] = 2, ["amount"] = 15L });

        JsonElement line = Fx.Lines(path).Single();
        Assert.Equal(2, line.GetProperty("params").GetProperty("count").GetInt32());
        Assert.Equal(15, line.GetProperty("params").GetProperty("amount").GetInt64());
        Assert.Equal(JsonValueKind.Null, line.GetProperty("char").ValueKind);
        string expected = Fx.Str("chronicle.absence_summary").Replace("{count}", "2", StringComparison.Ordinal).Replace("{amount}", "15", StringComparison.Ordinal);
        Assert.Equal(expected, line.GetProperty("text").GetString());
        Assert.Equal("-|absence_summary|" + Fx.T0, line.GetProperty("key").GetString());
    }

    private static string[] RawLines(string path) =>
        File.ReadAllText(path).Split('\n').Where(l => l.Length > 0).ToArray();

    [Fact]
    public void TornLastLineWithoutNewline_NextRecordStartsOnItsOwnLine()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        File.WriteAllText(path, "{\"key\":\"x|join|1\"}\n{ torn line", new System.Text.UTF8Encoding(false));

        var chronicle = new Chronicle(Fx.Data, Fx.Save(), path);
        chronicle.Record(ChronicleType.Join, Fx.T0, "hatsune_miku", None);

        string[] lines = RawLines(path);
        Assert.Equal(3, lines.Length);
        Assert.Equal("{ torn line", lines[1]);
        using JsonDocument last = JsonDocument.Parse(lines[2]);
        Assert.Equal("join", last.RootElement.GetProperty("type").GetString());
        Assert.EndsWith("\n", File.ReadAllText(path), StringComparison.Ordinal);
    }

    [Fact]
    public void FileEndingWithNewline_GetsNoBlankLine()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var first = new Chronicle(Fx.Data, Fx.Save(), path);
        first.Record(ChronicleType.Join, Fx.T0, "hatsune_miku", None);
        byte[] before = File.ReadAllBytes(path);

        var reopened = new Chronicle(Fx.Data, Fx.Save(), path);
        Assert.Equal(before, File.ReadAllBytes(path));
        reopened.Record(ChronicleType.Recruit, Fx.T0 + 1, "kagamine_rin", None);

        Assert.DoesNotContain("\n\n", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.Equal(2, Fx.Lines(path).Count);
    }
}
