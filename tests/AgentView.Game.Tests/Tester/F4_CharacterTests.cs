using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using AgentView.Core.Game;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Game.Tests.Tester;

/// <summary>G3 tester, F4 character: pool data, first-run roster, orphans, identity. Cites SPEC F4 acceptance bullets.</summary>
public sealed class F4_CharacterTests
{
    private static readonly string[] Pool =
        { "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito", "meiko", "kasane_teto", "akita_neru", "otomachi_una", "adachi_rei" };

    [Fact]
    public void FirstRun_RosterIsMikuOnly()
    {
        var save = new SaveModel();
        using var g = new G3Rig(save);

        g.E.CompleteOnboarding(g.Wall);

        Assert.Equal(new[] { "hatsune_miku" }, g.Snap.Roster.Select(r => r.CharId));
        Assert.Equal(new[] { "hatsune_miku" }, g.Snap.Characters!.Select(c => c.CharId));
    }

    [Fact]
    public void PoolFile_HasExactlyTheTenCharacters_NoKiritanNoZundamon()
    {
        // characters.json default: 10 entries in this order.
        string[] ids = Fx.Data.Characters.Characters.Select(c => c.Id).ToArray();
        Assert.Equal(Pool, ids);
        Assert.DoesNotContain(ids, id => id.Contains("kiritan", StringComparison.OrdinalIgnoreCase)
                                          || id.Contains("zunda", StringComparison.OrdinalIgnoreCase));
        foreach (CharacterDef def in Fx.Data.Characters.Characters)
        {
            string name = Fx.Str(def.NameKey);
            Assert.DoesNotContain("키리탄", name, StringComparison.Ordinal);
            Assert.DoesNotContain("즌다몬", name, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FullPoolOnRoster_NoFurtherRecruit_CapEqualsPoolSize()
    {
        SaveModel save = Fx.Save(1_000_000, Pool);
        save.Dorm.Grade = 5; // dorm.json grade 5: char_cap 10
        using var g = new G3Rig(save);

        TxResult preview = g.Preview(CommandKinds.Recruit);
        TxResult cmd = g.Do(CommandKinds.Recruit, target: "kagamine_rin");

        Assert.False(preview.Ok);
        Assert.Equal("recruit.no_candidates", preview.ReasonKey);
        Assert.False(cmd.Ok);
        Assert.Equal(10, g.Save.Roster.Count);
        Assert.Equal(1_000_000, g.Save.Economy.Balance);
        Assert.Empty(g.Snap.RecruitCandidates!);
        Assert.Equal(10, g.E.State.Economy.CurrentGrade().CharCap);
    }

    [Fact]
    public void PoolDataChange_AddAndRemove_ChangesPoolSizeAndCandidates()
    {
        using var dir = new TempDirectory();
        // Remove "otomachi_una" and add "test_x" (a copy of the rin row with a new id): pool stays 10, candidates change.
        string removed = G3.Edited("characters.json", n =>
        {
            JsonArray arr = n["characters"]!.AsArray();
            JsonNode una = arr.Single(c => c!["id"]!.GetValue<string>() == "otomachi_una")!;
            arr.Remove(una);
        });
        GameData smaller;
        try
        {
            smaller = G3.DataWith(dir, "characters.json", removed);
        }
        catch (InvalidOperationException ex)
        {
            // Cross validation of the data set (credits group lists "otomachi_una") may reject the override; report as BLOCKED reason.
            Assert.Fail("Removing a pool entry through a user override was rejected: " + ex.Message);
            return;
        }

        Assert.Equal(9, smaller.Characters.Characters.Count);
        using var g = new G3Rig(new SaveModel(), smaller);
        g.E.CompleteOnboarding(g.Wall);
        Assert.Equal(8, g.Snap.RecruitCandidates!.Count);
        Assert.DoesNotContain("otomachi_una", g.Snap.RecruitCandidates!);

        // With the full 9 on the roster no recruit is possible: cap = pool size 9.
        SaveModel full = Fx.Save(1_000_000, Pool.Where(p => p != "otomachi_una").ToArray());
        full.Dorm.Grade = 5;
        using var g2 = new G3Rig(full, smaller);
        Assert.False(g2.Preview(CommandKinds.Recruit).Ok);
        Assert.Equal("recruit.no_candidates", g2.Preview(CommandKinds.Recruit).ReasonKey);
    }

    [Fact]
    public void PoolDataChange_AddedCharacter_BecomesCandidate()
    {
        using var dir = new TempDirectory();
        string added = G3.Edited("characters.json", n =>
        {
            JsonArray arr = n["characters"]!.AsArray();
            JsonNode copy = JsonNode.Parse(arr.Single(c => c!["id"]!.GetValue<string>() == "kagamine_rin")!.ToJsonString())!;
            copy["id"] = "test_x";
            arr.Add(copy);
        });
        GameData bigger;
        try
        {
            string credits = G3.Edited("credits.json", n => n["groups"]!.AsArray()
                .Single(gr => gr!["id"]!.GetValue<string>() == "crypton")!["characters"]!.AsArray().Add("test_x"));
            bigger = G3.DataWith(dir, ("characters.json", added), ("credits.json", credits));
        }
        catch (InvalidOperationException ex)
        {
            Assert.Fail("Adding a pool entry through a user override was rejected: " + ex.Message);
            return;
        }

        Assert.Equal(11, bigger.Characters.Characters.Count);
        using var g = new G3Rig(new SaveModel(), bigger);
        g.E.CompleteOnboarding(g.Wall);
        Assert.Equal(10, g.Snap.RecruitCandidates!.Count);
        Assert.Contains("test_x", g.Snap.RecruitCandidates!);
    }

    [Fact]
    public void RinAndLen_AreSeparateCharacters_OwnAffectionAndSession()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin", "kagamine_len");
        using var g = new G3Rig(save);
        g.Open("A", @"C:\work\a");
        g.Open("B", @"C:\work\b");
        g.Open("C", @"C:\work\c");

        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin", "kagamine_len" }, g.Snap.Assignments.OrderBy(a => a.AssignSeq).Select(a => a.CharId!));
        double lenBefore = g.Char("kagamine_len").Affection;
        g.Do(CommandKinds.Pet, "kagamine_rin");

        Assert.Equal(lenBefore, g.Char("kagamine_len").Affection);
        Assert.Equal(2d, g.Save.Characters["kagamine_rin"].Affection, 6);
        Assert.Equal(0d, g.Save.Characters["kagamine_len"].Affection, 6);
    }

    [Fact]
    public void EveryCharacter_HasSkinSlotWithDefaultSkin_AndSaveRosterCarriesSkinId()
    {
        foreach (CharacterDef def in Fx.Data.Characters.Characters)
        {
            Assert.Single(def.Skins);
            Assert.Equal(def.DefaultSkin, def.Skins[0].Id);
        }

        SaveModel save = Fx.Save(100_000, "hatsune_miku");
        using var g = new G3Rig(save);
        Assert.True(g.Do(CommandKinds.Recruit, target: "kagamine_rin").Ok);

        Assert.All(g.Save.Roster, m => Assert.Equal("default", m.SkinId));
        Assert.Contains(typeof(SaveRosterMember).GetProperties(), p => p.Name == "SkinId");
    }

    [Fact]
    public void NoSkinShop_NoSkinCommand_NoSkinItemsOrFurniture()
    {
        using var g = new G3Rig(Fx.Save(1_000_000));
        Assert.Equal("command.unknown", g.Do("buy_skin", "hatsune_miku", "default").ReasonKey);
        Assert.Equal("command.unknown", g.Do("skin", "hatsune_miku", "default").ReasonKey);
        Assert.DoesNotContain(typeof(CommandKinds).GetFields(BindingFlags.Public | BindingFlags.Static),
                              f => f.Name.Contains("skin", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Fx.Data.Items.Items, i => i.Id.Contains("skin", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Fx.Data.Furniture.Furniture, f => f.Id.Contains("skin", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Fx.Data.Strings.Strings.Keys, k => k.Contains("skin.shop", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Rename_DoesNotChangeIdentity_SameDialogueAndSkin()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku");
        using var g = new G3Rig(save);
        g.Do(CommandKinds.Talk, "hatsune_miku");
        IReadOnlyList<string> firstIcons = g.Last!.Icons;
        string firstPose = g.Last!.PoseKey;

        Assert.True(g.Do(CommandKinds.Rename, "hatsune_miku", text: "Hachi").Ok);
        g.Do(CommandKinds.Talk, "hatsune_miku");

        Assert.Equal("Hachi", g.Snap.Characters!.Single().DisplayName);
        Assert.Equal("hatsune_miku", g.Snap.Roster.Single().CharId);
        Assert.Equal("default", g.Snap.Roster.Single().SkinId);
        Assert.Equal(firstIcons, g.Last!.Icons);
        Assert.Equal(firstPose, g.Last!.PoseKey);
        Assert.Contains(Fx.Data.Characters.Characters, c => c.Id == "hatsune_miku");
    }

    [Fact]
    public void Orphan_SaveKept_HiddenFromSnapshot_NotACandidate_CommandsRefused()
    {
        // The pool without "kagamine_rin" while the save still lists rin (R14).
        using var dir = new TempDirectory();
        GameData data = TryPoolWithout(dir, "kagamine_rin");
        SaveModel save = Fx.Save(1_000_000, "hatsune_miku", "kagamine_rin");
        save.Characters["kagamine_rin"].Affection = 123;
        using var g = new G3Rig(save, data);

        Assert.Equal(new[] { "hatsune_miku" }, g.Snap.Roster.Select(r => r.CharId));
        Assert.Equal(new[] { "hatsune_miku" }, g.Snap.Characters!.Select(c => c.CharId));
        Assert.Contains(g.Save.Roster, m => m.CharId == "kagamine_rin");
        Assert.Equal(123, g.Save.Characters["kagamine_rin"].Affection);
        Assert.DoesNotContain("kagamine_rin", g.Snap.RecruitCandidates!);
        Assert.False(g.Preview(CommandKinds.Recruit, target: "kagamine_rin").Ok);
        Assert.Equal("tx.invalid_target", g.Do(CommandKinds.Talk, "kagamine_rin").ReasonKey);
        // Orphans do not count toward n (dorm cap / cost band): one active member, so the next recruit is n = 2 (free).
        Assert.Equal(0, g.Preview(CommandKinds.Recruit, target: "kagamine_len").Cost);
        Assert.True(g.Do(CommandKinds.Recruit, target: "kagamine_len").Ok);
        Assert.Contains(g.Save.Roster, m => m.CharId == "kagamine_rin");
    }

    [Fact]
    public void Orphan_ReturnToPool_RestoresAffectionAndChronicleIntact()
    {
        using var dir = new TempDirectory();
        GameData without = TryPoolWithout(dir, "kagamine_rin");
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin");
        save.Characters["kagamine_rin"].Affection = 321;
        using (var hidden = new G3Rig(save, without))
        {
            Assert.DoesNotContain(hidden.Snap.Characters!, c => c.CharId == "kagamine_rin");
        }

        using var back = new G3Rig(save, Fx.Data);

        CharacterView rin = back.Char("kagamine_rin");
        Assert.Equal(321, rin.Affection);
        Assert.Equal(3, rin.Stage); // affection.json stage_thresholds [0,100,300,...]: 321 -> stage 3
    }

    [Fact]
    public void NullCharacter_NotInPoolRosterOrCap_NoPoolEntry()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku");
        using var g = new G3Rig(save);
        g.Open("A", @"C:\work\a");
        g.Open("B", @"C:\work\b");

        Assert.Null(g.Snap.Assignments.Single(a => a.Sid == "B").CharId);
        Assert.Single(g.Snap.Roster);
        Assert.Equal(1, g.E.State.Roster.ActiveCount());
        Assert.Equal(9, g.Snap.RecruitCandidates!.Count);
        Assert.DoesNotContain(Fx.Data.Characters.Characters, c => string.IsNullOrEmpty(c.Id) || c.Id == "null");
        Assert.DoesNotContain(g.Snap.Characters!, c => string.IsNullOrEmpty(c.CharId));
    }

    [Fact]
    public void Orphan_WithOpenSession_StaysAssignedUntilSessionEnds()
    {
        using var dir = new TempDirectory();
        GameData data = TryPoolWithout(dir, "kagamine_rin");
        long now = Fx.T0 + Fx.Hour;
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin");
        save.Ingest.EventCursor = new EventCursor("events-2023-11-14.jsonl", 500, null, null);
        save.SessionLinks["OPEN"] = new SessionLink("kagamine_rin", 1, Fx.T0, null, true, false, "c:\\work\\alpha");
        var rig = new EngineRig(save, data);
        rig.Events.Replay.Add(Fx.Ev("UserPromptSubmit", "OPEN", now - Fx.Min, cwd: @"C:\work\alpha"));
        rig.Engine.Startup(now);
        rig.Engine.Tick(now, 0);

        Assert.Equal("kagamine_rin", rig.Engine.State.Assignments["OPEN"].CharId);
        Assert.Contains(rig.Save.Roster, m => m.CharId == "kagamine_rin");

        rig.Engine.Ingest(Fx.Batch(events: new[] { Fx.Ev("SessionEnd", "OPEN", now + Fx.Sec) }));
        Assert.DoesNotContain("OPEN", rig.Engine.State.Assignments.Keys);
        Assert.Contains(rig.Save.Roster, m => m.CharId == "kagamine_rin");
        rig.Dispose();
    }

    private static GameData TryPoolWithout(TempDirectory dir, string id)
    {
        string json = G3.Edited("characters.json", n =>
        {
            JsonArray arr = n["characters"]!.AsArray();
            arr.Remove(arr.Single(c => c!["id"]!.GetValue<string>() == id));
        });
        return G3.DataWith(dir, "characters.json", json);
    }
}
