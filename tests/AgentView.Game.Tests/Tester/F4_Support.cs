using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;

namespace AgentView.Game.Tests.Tester;

/// <summary>
/// Shared helpers of the G3 tester files (F4 to F9). Everything goes through Engine.Command / Preview / Snapshot / Tick; the clock
/// is injected (wall = T0 + mono) and the Random seed is fixed by the caller.
/// </summary>
internal sealed class G3Rig : IDisposable
{
    private readonly EngineRig _rig;
    private long _mono;

    public G3Rig(SaveModel save, GameData? data = null, int seed = 1)
    {
        _rig = new EngineRig(save, data, seed);
        Wall = Fx.T0;
        _rig.Engine.Tick(Wall, _mono);
    }

    public Engine E => _rig.Engine;

    public SaveModel Save => _rig.Save;

    public EngineRig Rig => _rig;

    public long Wall { get; private set; }

    public BandModel Snap => E.Snapshot();

    public CharacterView Char(string id) => Snap.Characters!.Single(c => c.CharId == id);

    /// <summary>Advances wall and mono together in steps of at most 60 s (no gap, so every step is simulation time).</summary>
    public void Advance(long ms)
    {
        while (ms > 0)
        {
            long step = Math.Min(60 * Fx.Sec, ms);
            Wall += step;
            _mono += step;
            E.Tick(Wall, _mono);
            ms -= step;
        }
    }

    /// <summary>One tick that moves wall and mono by ms in a single step (a gap when above gap_threshold_sec: no simulation).</summary>
    public void Jump(long ms)
    {
        Wall += ms;
        _mono += ms;
        E.Tick(Wall, _mono);
    }

    public TxResult Do(string kind, string? charId = null, string? target = null, string? text = null, int qty = 1, SlotRef? slot = null) =>
        E.Command(new Command(kind, charId, target, text, qty, slot));

    public TxResult Preview(string kind, string? charId = null, string? target = null, string? text = null, int qty = 1, SlotRef? slot = null) =>
        E.Preview(new Command(kind, charId, target, text, qty, slot));

    public void Event(string ev, string sid, string? aid = null, string? tool = null, string? cwd = null) =>
        E.Ingest(Fx.Batch(events: new[] { Fx.Ev(ev, sid, Wall, aid, tool, cwd) }));

    public void Open(string sid, string cwd = @"C:\work\alpha") => Event("UserPromptSubmit", sid, cwd: cwd);

    public void Signal(SignalKind kind, string sid) =>
        E.Ingest(Fx.Batch(signals: new[] { Fx.Sig(kind, sid, Wall) }));

    public string MainUnitId(string sid)
    {
        Assignment a = Snap.Assignments.Single(x => x.Sid == sid);
        return AgentView.Core.Assign.UnitIds.MainInstanceId(sid, a.AssignSeq);
    }

    public UnitState MainState(string sid) => Snap.Sessions.Single(s => s.Sid == sid).MainState;

    public Reaction? Last => Snap.LastReaction;

    public List<string> ChronicleTypes() => _rig.ChronicleTypes();

    public void Dispose() => _rig.Dispose();
}

internal static class G3
{
    /// <summary>A save with miku plus the listed characters and the given balance, optionally with the default furniture.</summary>
    public static SaveModel SaveWith(long balance, params string[] roster) => Fx.Save(balance, roster);

    /// <summary>Loads the default data with one embedded file replaced by the given JSON text (user override directory).</summary>
    public static GameData DataWith(TempDirectory dir, string fileName, string json)
    {
        File.WriteAllText(dir.Combine(fileName), json);
        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(dir.Path);
        if (issues.Count > 0)
        {
            throw new InvalidOperationException("Override " + fileName + " rejected: " + issues[0].FirstErrorPath);
        }

        return data;
    }

    /// <summary>Loads the default data with several embedded files replaced by user overrides.</summary>
    public static GameData DataWith(TempDirectory dir, params (string FileName, string Json)[] files)
    {
        foreach ((string name, string json) in files)
        {
            File.WriteAllText(dir.Combine(name), json);
        }

        (GameData data, IReadOnlyList<DataIssue> issues) = GameDataLoader.Load(dir.Path);
        if (issues.Count > 0)
        {
            throw new InvalidOperationException("Override rejected: " + issues[0].FileName + " " + issues[0].FirstErrorPath);
        }

        return data;
    }

    /// <summary>The embedded default of a file edited by the callback (to build an override text).</summary>
    public static string Edited(string fileName, Action<JsonNode> edit)
    {
        JsonNode node = DataFiles.ReadDefaultNode(fileName);
        edit(node);
        return node.ToJsonString();
    }

    public static SaveFurnitureItem Item(string iid, string defId, SlotRef? placed = null, string? owner = null, bool isDefault = false) =>
        new() { Iid = iid, DefId = defId, Placed = placed, OwnerChar = owner, IsDefault = isDefault };
}
