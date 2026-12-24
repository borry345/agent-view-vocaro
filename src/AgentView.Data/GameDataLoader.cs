using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentView.Core.Types;

namespace AgentView.Data;

/// <summary>Loads the 21 data files: embedded defaults, per-file user overrides, schema then cross validation (F20, N13).</summary>
public static class GameDataLoader
{
    /// <summary>
    /// Loads data from embedded defaults and user overrides in overrideDir. A user file that fails parsing, schema or cross
    /// validation is dropped in favour of the default and reported as a DataIssue. Throws InvalidDataException when the
    /// embedded defaults themselves are invalid (deployment defect).
    /// </summary>
    public static (GameData Data, IReadOnlyList<DataIssue> Issues) Load(string overrideDir)
    {
        var issues = new List<DataIssue>();
        var builtin = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        var active = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        var userSourced = new HashSet<string>(StringComparer.Ordinal);

        foreach (string name in DataFiles.All)
        {
            JsonNode defaults = LoadBuiltin(name);
            builtin[name] = defaults;
            active[name] = defaults;

            JsonNode? user = TryLoadUser(overrideDir, name, issues);
            if (user is not null)
            {
                active[name] = user;
                userSourced.Add(name);
            }
        }

        while (true)
        {
            GameData data = Build(active);
            IReadOnlyList<DataIssue> cross = CrossValidator.Validate(data);
            if (cross.Count == 0)
            {
                return (data, issues);
            }

            bool reverted = false;
            foreach (DataIssue issue in cross)
            {
                if (userSourced.Remove(issue.FileName))
                {
                    active[issue.FileName] = builtin[issue.FileName];
                    issues.Add(issue);
                    reverted = true;
                }

                if (issue.PeerFileName is not null && userSourced.Remove(issue.PeerFileName))
                {
                    active[issue.PeerFileName] = builtin[issue.PeerFileName];
                    issues.Add(new DataIssue(issue.PeerFileName, issue.FirstErrorPath, issue.FileName));
                    reverted = true;
                }
            }

            if (!reverted)
            {
                DataIssue first = cross[0];
                throw new InvalidDataException(
                    "Embedded default data failed cross validation: " + first.FileName + " " + first.FirstErrorPath);
            }
        }
    }

    private static JsonNode LoadBuiltin(string name)
    {
        JsonNode node = DataFiles.ReadDefaultNode(name);
        IReadOnlyList<DataIssue> schemaIssues = SchemaValidator.Validate(name, node);
        if (schemaIssues.Count > 0)
        {
            throw new InvalidDataException(
                "Embedded default " + name + " failed schema validation at " + schemaIssues[0].FirstErrorPath);
        }

        // Deserialization of the defaults must succeed; Build would throw otherwise.
        return node;
    }

    private static JsonNode? TryLoadUser(string overrideDir, string name, List<DataIssue> issues)
    {
        if (string.IsNullOrEmpty(overrideDir))
        {
            return null;
        }

        string path = Path.Combine(overrideDir, name);
        if (!File.Exists(path))
        {
            return null;
        }

        JsonNode? node;
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            node = JsonNode.Parse(StripBom(bytes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            issues.Add(new DataIssue(name, "/", null));
            return null;
        }

        if (node is null)
        {
            issues.Add(new DataIssue(name, "/", null));
            return null;
        }

        IReadOnlyList<DataIssue> schemaIssues = SchemaValidator.Validate(name, node);
        if (schemaIssues.Count > 0)
        {
            issues.Add(schemaIssues[0]);
            return null;
        }

        try
        {
            Deserialize(name, node);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            issues.Add(new DataIssue(name, "/", null));
            return null;
        }

        return node;
    }

    private static ReadOnlySpan<byte> StripBom(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;
        return span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? span.Slice(3) : span;
    }

    private static GameData Build(Dictionary<string, JsonNode> files)
    {
        return new GameData(
            Get<CharactersData>(files, DataFiles.Characters),
            Get<StringTable>(files, DataFiles.Strings),
            Get<DialogueData>(files, DataFiles.Dialogue),
            Get<ChatterConfig>(files, DataFiles.Chatter),
            Get<ChronicleConfig>(files, DataFiles.Chronicle),
            Get<EconomyConfig>(files, DataFiles.Economy),
            Get<DormConfig>(files, DataFiles.Dorm),
            Get<FurnitureData>(files, DataFiles.Furniture),
            Get<ItemsData>(files, DataFiles.Items),
            Get<MoodConfig>(files, DataFiles.Mood),
            Get<AffectionConfig>(files, DataFiles.Affection),
            Get<InteractionsConfig>(files, DataFiles.Interactions),
            Get<TimingConfig>(files, DataFiles.Timing),
            Get<HookMappingConfig>(files, DataFiles.HookMapping),
            Get<PosesConfig>(files, DataFiles.Poses),
            Get<UiConfig>(files, DataFiles.Ui),
            Get<CreditsData>(files, DataFiles.Credits),
            Get<BadgesConfig>(files, DataFiles.Badges),
            Get<DesktopConfig>(files, DataFiles.Desktop),
            Get<BehaviorsConfig>(files, DataFiles.Behaviors),
            Get<EmotesConfig>(files, DataFiles.Emotes));
    }

    private static T Get<T>(Dictionary<string, JsonNode> files, string name)
    {
        return files[name].Deserialize<T>(DataFiles.JsonOptions)
            ?? throw new InvalidDataException(name + " deserialized to null.");
    }

    private static object Deserialize(string name, JsonNode node)
    {
        var single = new Dictionary<string, JsonNode>(StringComparer.Ordinal) { [name] = node };
        return name switch
        {
            DataFiles.Characters => Get<CharactersData>(single, name),
            DataFiles.Strings => Get<StringTable>(single, name),
            DataFiles.Dialogue => Get<DialogueData>(single, name),
            DataFiles.Chatter => Get<ChatterConfig>(single, name),
            DataFiles.Chronicle => Get<ChronicleConfig>(single, name),
            DataFiles.Economy => Get<EconomyConfig>(single, name),
            DataFiles.Dorm => Get<DormConfig>(single, name),
            DataFiles.Furniture => Get<FurnitureData>(single, name),
            DataFiles.Items => Get<ItemsData>(single, name),
            DataFiles.Mood => Get<MoodConfig>(single, name),
            DataFiles.Affection => Get<AffectionConfig>(single, name),
            DataFiles.Interactions => Get<InteractionsConfig>(single, name),
            DataFiles.Timing => Get<TimingConfig>(single, name),
            DataFiles.HookMapping => Get<HookMappingConfig>(single, name),
            DataFiles.Poses => Get<PosesConfig>(single, name),
            DataFiles.Ui => Get<UiConfig>(single, name),
            DataFiles.Credits => Get<CreditsData>(single, name),
            DataFiles.Badges => Get<BadgesConfig>(single, name),
            DataFiles.Desktop => Get<DesktopConfig>(single, name),
            DataFiles.Behaviors => Get<BehaviorsConfig>(single, name),
            DataFiles.Emotes => Get<EmotesConfig>(single, name),
            _ => throw new InvalidOperationException("Unknown data file " + name + "."),
        };
    }
}
