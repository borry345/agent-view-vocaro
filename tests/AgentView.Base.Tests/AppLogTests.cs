using System;
using System.IO;
using System.Linq;
using System.Text;
using AgentView.Core.Logging;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class AppLogTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        AppLog.ResetForTests();
        _temp.Dispose();
    }

    [Fact]
    public void Write_UsesInjectedClockAndFormat()
    {
        var clock = new FakeClock(TestSupport.FixedWallMs);
        AppLog.Init(_temp.Path, clock);

        AppLog.Write(LogLevel.Info, "Base", "hello");
        clock.Advance(1_500);
        AppLog.Write(LogLevel.Warn, "Base", "two\nlines");

        string text = File.ReadAllText(Path.Combine(_temp.Path, AppLog.FileName), Encoding.UTF8);
        Assert.Equal(
            "[2026-11-09T12:34:56.000Z] [INFO] [Base] hello\r\n" +
            "[2026-11-09T12:34:57.500Z] [WARN] [Base] two lines\r\n",
            text);
    }

    [Fact]
    public void Write_BeforeInit_IsDropped()
    {
        AppLog.ResetForTests();
        AppLog.Write(LogLevel.Error, "Base", "nowhere");
        Assert.Empty(Directory.GetFiles(_temp.Path));
    }

    [Fact]
    public void Rotation_KeepsAtMostThreeFilesOfOneMegabyte()
    {
        AppLog.Init(_temp.Path, new FakeClock(TestSupport.FixedWallMs));
        string big = new string('x', 100 * 1024);
        for (int i = 0; i < 45; i++)
        {
            AppLog.Write(LogLevel.Info, "Base", big);
        }

        string[] files = Directory.GetFiles(_temp.Path).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray()!;
        Assert.Equal(new[] { "app.log", "app.log.1", "app.log.2" }, files);
        foreach (string file in files)
        {
            Assert.True(new FileInfo(Path.Combine(_temp.Path, file)).Length <= AppLog.MaxFileBytes);
        }
    }
}
