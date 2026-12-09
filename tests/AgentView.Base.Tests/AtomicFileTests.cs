using System;
using System.IO;
using System.Text;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class AtomicFileTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Write_CreatesFileAndRemovesTmp()
    {
        string path = _temp.Combine("sub", "file.json");
        Assert.True(AtomicFile.Write(path, Encoding.UTF8.GetBytes("{}"), new FileMover()));
        Assert.Equal("{}", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Write_ReplacesExistingFile()
    {
        string path = _temp.Combine("file.json");
        File.WriteAllText(path, "old");
        Assert.True(AtomicFile.Write(path, Encoding.UTF8.GetBytes("new"), new FileMover()));
        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void Write_AllAttemptsFail_ReturnsFalse_TargetUnchanged()
    {
        string path = _temp.Combine("file.json");
        File.WriteAllText(path, "old");
        var mover = new FakeFileMover();
        for (int i = 0; i < 5; i++)
        {
            mover.EnqueueFailure(i % 2 == 0 ? new IOException("locked") : new UnauthorizedAccessException("scanner"));
        }

        Assert.False(AtomicFile.Write(path, Encoding.UTF8.GetBytes("new"), mover, retries: 5, retryMs: 0));
        Assert.Equal(5, mover.MoveCalls);
        Assert.Equal("old", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Write_TransientFailure_Retried()
    {
        string path = _temp.Combine("file.json");
        var mover = new FakeFileMover();
        mover.EnqueueFailure(new IOException("locked"));
        mover.EnqueueFailure(new UnauthorizedAccessException("scanner"));

        Assert.True(AtomicFile.Write(path, Encoding.UTF8.GetBytes("ok"), mover, retries: 5, retryMs: 0));
        Assert.Equal(3, mover.MoveCalls);
        Assert.Equal("ok", File.ReadAllText(path));
    }
}
