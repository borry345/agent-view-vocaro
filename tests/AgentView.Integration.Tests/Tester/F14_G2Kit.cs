using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgentView.Core.Io;
using AgentView.Core.Types;
using AgentView.Save;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests.Tester;

/// <summary>Shared helpers of the G2 tester files (F14, F17, F18, F19). Test code only.</summary>
internal static class G2Kit
{
    /// <summary>Writes model as the only save of an empty home and returns the bytes of save.json.</summary>
    public static byte[] WriteSave(Paths paths, SaveModel model)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(paths.SavePath)!);
        var store = new SaveStore(new FakeClock(1_700_000_000_000), new FileMover());
        Assert.Equal(LoadStatus.Fresh, store.Load(paths).Status);
        Assert.True(store.Save(model));
        return File.ReadAllBytes(paths.SavePath);
    }

    /// <summary>A save with every field group that F14 lists populated; all stamps are relative to b (the past of any test now).</summary>
    public static SaveModel Rich(long b)
    {
        var m = new SaveModel { FirstRunMs = b, LastGameDay = 3, SimClockMs = 123_456, Onboarded = true };
        m.Economy.Balance = 777;
        m.Economy.TokenRemainder = 4_321;
        m.Roster.Add(new SaveRosterMember { CharId = "hatsune_miku", JoinSeq = 1, JoinedAt = b, SkinId = "default", DisplayName = null });
        m.Roster.Add(new SaveRosterMember { CharId = "kagamine_rin", JoinSeq = 2, JoinedAt = b + 5_000, SkinId = "default", DisplayName = "Starlight" });
        m.Favorites.Add(new Favorite("kagamine_rin", b + 9_000));
        m.Favorites.Add(new Favorite("hatsune_miku", b + 3_000));
        m.Characters["hatsune_miku"] = new SaveCharacterState { Mood = 61.5, Affection = 12.25, GResetSimMs = 5_000, Xp = 33.5 };
        m.Characters["kagamine_rin"] = new SaveCharacterState { Mood = 20, Affection = 3.5, GResetSimMs = 0, Xp = 1.25 };
        m.Dorm.Grade = 2;
        m.Dorm.Upgrade = new DormUpgrade(3, b + 1_000, 6L * 3_600_000);
        m.Furniture.Add(new SaveFurnitureItem { Iid = "f1", DefId = "desk_basic", Placed = new SlotRef("floor", 0), IsDefault = true });
        m.Furniture.Add(new SaveFurnitureItem { Iid = "f2", DefId = "sofa", Placed = null });
        m.Furniture.Add(new SaveFurnitureItem { Iid = "f3", DefId = "plant", Placed = new SlotRef("floor", 1), OwnerChar = "kagamine_rin" });
        m.Furniture.Add(new SaveFurnitureItem { Iid = "f4", DefId = "poster", Placed = null, OwnerChar = "hatsune_miku" });
        m.Items["baguette"] = 4;
        m.Items["karaage"] = 1;
        m.SessionLinks["s1"] = new SessionLink("hatsune_miku", 2, b + 10_000, b + 20_000, true, true, "demo");
        m.NullSessions.Add(new NullSession("s9", @"C:\other", b + 30_000));
        m.FolderRegulars["demo"] = "kagamine_rin";
        m.CheerCooldowns["s1#m2"] = b + 40_000;
        m.LastBigGiftMs["hatsune_miku"] = b + 50_000;
        m.Streaks["hatsune_miku"] = new Dictionary<string, StreakState> { ["pet"] = new StreakState(b + 60_000, 3) };
        m.Ingest.EventCursor = new EventCursor("events-2026-11-09.jsonl", 120, null, null);
        m.Ingest.TranscriptCursors["s1"] = new FileCursor(10, 20, 30);
        m.Ingest.SeenIds["msg_1"] = new SeenIdEntry(300, b + 70_000);
        m.Ingest.LastIngestMs = b + 80_000;
        m.GateClosedAt = b + 90_000;
        m.Settings.SortKey = "join_order";
        m.Settings.BandPos = new BandPosition("DISPLAY1", 800);
        m.Settings.BandLocked = true;
        m.Settings.BandStowed = true;
        m.Settings.BarScope = "everyone";
        m.Settings.LabelSource = "folder";
        m.Settings.Tooltip = false;
        m.Settings.HintsShown.Add("onboarding_idle_card");
        m.Tucked.Chars.Add("hatsune_miku");
        m.Tucked.NullSids.Add("s9");
        m.OnLeave.Add("kagamine_rin");
        m.Settings.BandHidden = true;
        m.Settings.Autostart = true;
        m.Hook.Installed = true;
        m.Hook.InstalledAtMs = b + 1_000;
        m.Hook.LastSelftestOk = true;
        return m;
    }

    /// <summary>Property-name order independent text of a model (used for equality of whole models).</summary>
    public static string Json(object value) => JsonSerializer.Serialize(value);

    /// <summary>Chronicle lines as cloned JSON elements in file order.</summary>
    public static List<JsonElement> RawChronicle(Home home)
    {
        if (!File.Exists(home.Paths.ChroniclePath))
        {
            return new List<JsonElement>();
        }

        return File.ReadAllLines(home.Paths.ChroniclePath, System.Text.Encoding.UTF8)
            .Where(l => l.Length > 0)
            .Select(l =>
            {
                using JsonDocument doc = JsonDocument.Parse(l);
                return doc.RootElement.Clone();
            })
            .ToList();
    }

    /// <summary>First run as the app does it: the onboarding self test leaves one hook line in the events folder before the baseline.</summary>
    public static World Onboard(Home home, long now)
    {
        home.AppendEvent("AgentviewSelfTest", "selftest", now - 1_000);
        return World.FirstRun(home, now);
    }

    /// <summary>Saves the running world and starts a new one over the same home at now (an app restart).</summary>
    public static World SaveAndRestart(World app, long now)
    {
        Assert.True(app.Store.Save(app.Save));
        return World.Restart(app.Home, now);
    }
}
