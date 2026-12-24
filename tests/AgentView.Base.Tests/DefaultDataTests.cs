using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>Content checks of the built-in data against SPEC/TECH defaults.</summary>
public sealed class DefaultDataTests
{
    private static readonly GameData Data = TestSupport.Defaults();

    [Fact]
    public void CharacterPool_IsExactlyTheTenSpecCharacters()
    {
        Assert.Equal(
            new[] { "hatsune_miku", "kagamine_rin", "kagamine_len", "megurine_luka", "kaito", "meiko", "kasane_teto", "akita_neru", "otomachi_una", "adachi_rei" },
            Data.Characters.Characters.Select(c => c.Id).ToArray());
        Assert.All(Data.Characters.Characters, c => Assert.Single(c.Skins));
    }

    [Fact]
    public void StateDisplayNames_MatchSpecDefaults()
    {
        var s = Data.Strings.Strings;
        Assert.Equal("일하는 중", s["state.working"]);
        Assert.Equal("질문 있어요", s["state.asking"]);
        Assert.Equal("허락해 주세요", s["state.permission"]);
        Assert.Equal("콧노래 중", s["state.humming"]);
        Assert.Equal("심심해요", s["state.bored"]);
        Assert.Equal("퇴근", s["state.off_duty"]);
        Assert.Equal("(미배정)", s["null.name"]);
    }

    [Theory]
    [InlineData("install.settings_not_json")]
    [InlineData("install.settings_duplicate_key")]
    [InlineData("install.settings_unreadable")]
    [InlineData("install.settings_changed")]
    [InlineData("install.hooks_not_object")]
    [InlineData("install.backup_failed")]
    [InlineData("install.write_failed")]
    [InlineData("install.state_write_failed")]
    [InlineData("tx.invalid_target")]
    [InlineData("recruit.invalid_pick")]
    [InlineData("cheer.not_working")]
    [InlineData("command.unknown")]
    public void ReasonKeys_HaveKoreanText(string key)
    {
        Assert.True(Data.Strings.Strings.TryGetValue(key, out string? text), key);
        Assert.False(string.IsNullOrWhiteSpace(text));
    }

    [Fact]
    public void UiKeysConstants_AllExistInStrings()
    {
        // Read as text: Base.Tests must not reference AgentView.App (reference graph), same approach as PolicyTests.
        string root = TestSupport.RepoRoot();
        string uiKeys = File.ReadAllText(Path.Combine(root, "src", "AgentView.App", "UiKeys.cs"), Encoding.UTF8);
        List<string> literals = Regex.Matches(uiKeys, "\"(ui\\.[a-z0-9_.]+)\"")
            .Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
        Assert.True(literals.Count >= 50, "Expected the ui.* constants of UiKeys.cs, found " + literals.Count + ".");

        var strings = Data.Strings.Strings;
        var missing = new List<string>();
        foreach (string key in literals)
        {
            if (key == "ui.hook_status.")
            {
                // Prefix constant: every HookStatus member (R11) needs its snake_case display key.
                string hookStatus = File.ReadAllText(Path.Combine(root, "src", "AgentView.Installer", "HookStatus.cs"), Encoding.UTF8);
                string body = hookStatus.Substring(hookStatus.IndexOf('{', StringComparison.Ordinal));
                List<string> members = Regex.Matches(body, "(?m)^\\s*([A-Z][A-Za-z0-9]*)\\s*,?\\s*$").Select(m => m.Groups[1].Value).ToList();
                Assert.Equal(8, members.Count);
                foreach (string member in members)
                {
                    string full = key + Regex.Replace(member, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
                    if (!strings.ContainsKey(full))
                    {
                        missing.Add(full);
                    }
                }
            }
            else if (key.EndsWith('.'))
            {
                if (!strings.Keys.Any(k => k.StartsWith(key, StringComparison.Ordinal)))
                {
                    missing.Add(key + "*");
                }
            }
            else if (!strings.ContainsKey(key))
            {
                missing.Add(key);
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void TechDefaults_AreUsedVerbatim()
    {
        Assert.Equal(new[] { 120, 360 }, Data.Chatter.IntervalSec.ToArray());
        Assert.Equal(50, Data.Economy.SnackCost);
        Assert.Equal(20, Data.Economy.XpTurnCap);
        Assert.Equal(new[] { 0d, 100, 300, 600, 1000, 1500 }, Data.Affection.StageThresholds.ToArray());
        Assert.Equal(2000, Data.Affection.Max);
        Assert.Equal(4, Data.Affection.PetHighStageMin);
        Assert.Equal(new MoodBands(33, 67), Data.Mood.Bands);
        Assert.Equal(12, Data.Interactions.Rename.MaxLen);
        Assert.Equal(4, Data.Chronicle.Subtitle.DisplaySec);
        Assert.Equal(5, Data.Chronicle.Subtitle.QueueMax);
        Assert.Equal(5L * 1024 * 1024, Data.Chronicle.RotateBytes);
        Assert.Equal(2, Data.Dorm.Grades[0].CharCap);
        Assert.Equal(new[] { "bed_basic", "desk_basic" }, Data.Furniture.Defaults.Select(d => d.DefId).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Empty(Data.Items.SnackExceptions);
        Assert.False(Data.HookMapping.HeadlessTurnEndFallback);
        Assert.Equal("~♪", Data.Ui.Bubble["humming"]);
        Assert.Null(Data.Ui.Bubble["working"]);
    }

    [Fact]
    public void Emotes_AreSingleGlyphs_AndTheLinesUseThem_F20()
    {
        Assert.Equal(23, Data.Emotes.Emotes.Count);
        Assert.All(Data.Emotes.Emotes.Values, g => Assert.Single(g.EnumerateRunes()));
        Assert.Equal("\U0001F642", Data.Emotes.Emotes["smile"]);
        Assert.Equal(new[] { "chat > smile", "coffee > thumbsup", "star > blush", "heart > heart", "tease > anger dizzy grin sweat", "note" },
            Data.Chatter.Lines.Select(l => l.Reply is null ? l.Icon : l.Icon + " > " + string.Join(' ', l.Reply)));
        Assert.Equal(
            new[]
            {
                "talk.normal tired", "talk.normal smile", "talk.normal grin", "talk.normal laptop", "talk.normal heart", "talk.refuse stop",
                "snack.normal yum", "snack.like starstruck", "snack.full dizzy",
                "pet.normal blush", "pet.special_like hearts", "pet.special_refuse stop",
                "gift.normal gift smile", "gift.like gift love", "gift.full gift stop",
                "cheer.normal muscle", "cheer.invalid ok",
            },
            Data.Dialogue.Sets["default"].Select(l => l.Action + "." + l.Reaction + " " + string.Join(' ', l.Icons)));
    }

    [Fact]
    public void Credits_TextIsCopiedVerbatimFromDraft()
    {
        string draft = File.ReadAllText(Path.Combine(TestSupport.RepoRoot(), "docs", "design", "credits_draft.md"), Encoding.UTF8)
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        var draftLines = draft.Split('\n').ToHashSet(StringComparer.Ordinal);

        var texts = Data.Credits.Groups.Select(g => g.Text)
            .Append(Data.Credits.Notice.Ko).Append(Data.Credits.Notice.En).Append(Data.Credits.Footer);
        foreach (string text in texts)
        {
            foreach (string line in text.Split('\n'))
            {
                Assert.Contains(line, draftLines);
            }
        }

        // Every non-heading body line of the draft appears somewhere in credits.json.
        string all = string.Join("\n", texts);
        foreach (string line in draftLines.Where(l => l.Length > 0 && !l.StartsWith("# ", StringComparison.Ordinal)))
        {
            Assert.Contains(line, all, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DataReferenceCopies_AreDeployedNextToTheBinaries()
    {
        foreach (string file in DataFiles.All)
        {
            string copy = Path.Combine(AppContext.BaseDirectory, "data-reference", file);
            Assert.True(File.Exists(copy), copy);
            Assert.Equal(DataFiles.ReadDefaultText(file), File.ReadAllText(copy, Encoding.UTF8));
        }

        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "data-reference", "schemas", "save.schema.json")));
    }
}
