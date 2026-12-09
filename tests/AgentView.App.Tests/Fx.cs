using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Types;
using AgentView.Data;

namespace AgentView.App.Tests;

/// <summary>Fixtures: embedded default data and small BandModel builders (no windows, no files written).</summary>
internal static class Fx
{
    private static readonly Lazy<GameData> DefaultData = new(() =>
        GameDataLoader.Load(Path.Combine(Path.GetTempPath(), "agentview-app-tests-no-override-" + Guid.NewGuid().ToString("N"))).Data);

    /// <summary>Default data (embedded resources only).</summary>
    public static GameData Defaults => DefaultData.Value;

    /// <summary>Grade row by number.</summary>
    public static DormGrade Grade(int grade = 1) => Defaults.Dorm.Grades.First(g => g.Grade == grade);

    /// <summary>Roster entry.</summary>
    public static RosterEntry R(string charId, int joinSeq) => new(charId, joinSeq, joinSeq * 1000L, "default", null, false);

    /// <summary>Character view with a display name and stage.</summary>
    public static CharacterView C(string charId, string name, int stage = 1) =>
        new(charId, name, "default", 50, MoodBand.Mid, 0, stage, false, 0);

    /// <summary>Open session with a main state and optional sub units (aid, number, state).</summary>
    public static SessionView S(string sid, UnitState main, string? cwd = null, params (string Aid, int Number, UnitState State)[] subs)
    {
        var units = new List<UnitStateView> { new(sid, null, 1, main, 0, null) };
        units.AddRange(subs.Select(s => new UnitStateView(sid, s.Aid, s.Number, s.State, 0, null)));
        return new SessionView(sid, cwd ?? @"C:\work\" + sid, main, 0, units, false, main);
    }

    /// <summary>Assignment of sid to charId (null = null character) at assignedAt.</summary>
    public static Assignment A(string sid, string? charId, long assignedAt = 0) => new(sid, charId, assignedAt, 1, null);

    /// <summary>Placed floor furniture.</summary>
    public static FurnitureView F(string iid, string defId, int floorIndex) => new(iid, defId, new SlotRef("floor", floorIndex), null, false);

    /// <summary>Default furniture: desk at zone 1 (index 0), bed at zone 4 (index 3).</summary>
    public static IReadOnlyList<FurnitureView> DefaultFurniture() => new[] { F("i1", "desk_basic", 0), F("i2", "bed_basic", 3) };

    /// <summary>BandModel builder.</summary>
    public static BandModel Model(IReadOnlyList<RosterEntry> roster, IReadOnlyList<SessionView>? sessions = null,
                                  IReadOnlyList<Assignment>? assignments = null, IReadOnlyList<string>? favorites = null,
                                  string sortKey = "favorite_affection", IReadOnlyList<FurnitureView>? furniture = null,
                                  IReadOnlyList<CharacterView>? characters = null, int grade = 1, long gameDay = 1,
                                  IReadOnlyList<ClosedSessionView>? recentlyClosed = null, IReadOnlyList<string>? candidates = null) =>
        new(0, grade, 0, roster, sessions ?? Array.Empty<SessionView>(), assignments ?? Array.Empty<Assignment>(),
            favorites ?? Array.Empty<string>(), sortKey, null, null, characters, furniture ?? DefaultFurniture(),
            new Dictionary<string, long>(), Array.Empty<string>(), null, null, null, gameDay,
            recentlyClosed ?? Array.Empty<ClosedSessionView>(), candidates ?? Array.Empty<string>());

    /// <summary>Repository root (folder holding AgentView.sln).</summary>
    public static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "AgentView.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("AgentView.sln not found above the test output.");
    }
}
