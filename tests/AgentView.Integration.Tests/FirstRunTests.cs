using System.IO;
using System.Linq;
using AgentView.Core.Time;
using AgentView.Core.Types;
using AgentView.Ingest;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>E2E-1: first run (onboarding finish) -> hook lines in the event file -> real IngestWorker -> Engine (TA1, TA2).</summary>
public sealed class FirstRunTests
{
    [Fact]
    public void FirstRun_HookLinesThroughIngestWorker_OpensAssignsMikuThenHums()
    {
        using var home = new Home();
        long t0 = home.T0;
        World app = World.FirstRun(home, t0);

        Assert.Equal(LoadStatus.Fresh, app.Loaded.Status);
        Assert.Null(app.Loaded.NoticeKey);
        Assert.True(app.Save.Onboarded);
        Assert.Equal(t0, app.Save.FirstRunMs);
        Assert.Equal(new[] { "hatsune_miku" }, app.Engine.Snapshot().Roster.Select(r => r.CharId));
        Assert.Equal(0, app.LastReport!.EventsReplayed);
        Assert.Equal(new[] { ("join", t0) }, home.Chronicle());

        home.AppendEvent("UserPromptSubmit", "s1", t0 + World.Sec);
        home.AppendEvent("PostToolUse", "s1", t0 + (2 * World.Sec), tool: "Bash");
        app.Tick(t0 + (2 * World.Sec));
        var worker = new IngestWorker(app.Events, app.Transcripts, new SystemClock(), app.Data.Timing);
        worker.Start();
        BandModel working;
        BandModel humming;
        try
        {
            working = app.ConsumeUntil(worker, m => m.Sessions.Count == 1);

            home.AppendEvent("Stop", "s1", t0 + (3 * World.Sec));
            humming = app.ConsumeUntil(worker, m => m.Sessions.Count == 1 && World.Shown(m.Sessions[0]) == UnitState.Humming);
        }
        finally
        {
            worker.Stop();
        }

        SessionView opened = Assert.Single(working.Sessions);
        Assert.Equal("s1", opened.Sid);
        Assert.Equal(Home.Cwd, opened.Cwd);
        Assert.Equal(UnitState.Working, World.Shown(opened));
        Assert.Equal(new Assignment("s1", "hatsune_miku", t0 + World.Sec, 1, null), Assert.Single(working.Assignments));

        SessionView hummed = Assert.Single(humming.Sessions);
        Assert.Equal(UnitState.Humming, hummed.MainState);
        Assert.Equal(new Assignment("s1", "hatsune_miku", t0 + World.Sec, 1, null), Assert.Single(humming.Assignments));
        Assert.Equal(new[] { ("join", t0), ("session_start", t0 + World.Sec) }, home.Chronicle());

        // Applied cursor (F3): the save holds the cursor of the last applied batch, at the end of the only event file.
        EventCursor applied = Assert.IsType<EventCursor>(app.Save.Ingest.EventCursor);
        Assert.Equal(app.Events.Cursor, applied);
        Assert.Equal(new FileInfo(Path.Combine(home.Paths.EventsDir, applied.File!)).Length, applied.Offset);

        app.Scheduler.FlushNow();
        Assert.True(File.Exists(home.Paths.SavePath));
        Assert.False(app.Scheduler.IsDirty);
    }
}
