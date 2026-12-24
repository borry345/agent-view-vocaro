using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentView.Data;

/// <summary>Names of the 21 content data files and access to the embedded defaults and schemas.</summary>
public static class DataFiles
{
    /// <summary>characters.json</summary>
    public const string Characters = "characters.json";

    /// <summary>strings.ko.json</summary>
    public const string Strings = "strings.ko.json";

    /// <summary>dialogue.json</summary>
    public const string Dialogue = "dialogue.json";

    /// <summary>chatter.json</summary>
    public const string Chatter = "chatter.json";

    /// <summary>chronicle.json</summary>
    public const string Chronicle = "chronicle.json";

    /// <summary>economy.json</summary>
    public const string Economy = "economy.json";

    /// <summary>dorm.json</summary>
    public const string Dorm = "dorm.json";

    /// <summary>furniture.json</summary>
    public const string Furniture = "furniture.json";

    /// <summary>items.json</summary>
    public const string Items = "items.json";

    /// <summary>mood.json</summary>
    public const string Mood = "mood.json";

    /// <summary>affection.json</summary>
    public const string Affection = "affection.json";

    /// <summary>interactions.json</summary>
    public const string Interactions = "interactions.json";

    /// <summary>timing.json</summary>
    public const string Timing = "timing.json";

    /// <summary>hook_mapping.json</summary>
    public const string HookMapping = "hook_mapping.json";

    /// <summary>poses.json</summary>
    public const string Poses = "poses.json";

    /// <summary>ui.json</summary>
    public const string Ui = "ui.json";

    /// <summary>credits.json</summary>
    public const string Credits = "credits.json";

    /// <summary>badges.json</summary>
    public const string Badges = "badges.json";

    /// <summary>desktop.json</summary>
    public const string Desktop = "desktop.json";

    /// <summary>behaviors.json</summary>
    public const string Behaviors = "behaviors.json";

    /// <summary>emotes.json</summary>
    public const string Emotes = "emotes.json";

    /// <summary>Save file name used for the save schema.</summary>
    public const string Save = "save.json";

    /// <summary>All content data files in load order.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        Characters, Strings, Dialogue, Chatter, Chronicle, Economy, Dorm, Furniture, Items,
        Mood, Affection, Interactions, Timing, HookMapping, Poses, Ui, Credits, Badges, Desktop, Behaviors, Emotes,
    };

    /// <summary>Reads an embedded default data file (UTF-8 text) by file name.</summary>
    public static string ReadDefaultText(string fileName) => ReadResource("Default/" + fileName);

    /// <summary>Parses an embedded default data file into a mutable tree (handy for tests and tools).</summary>
    public static JsonNode ReadDefaultNode(string fileName)
    {
        return JsonNode.Parse(ReadDefaultText(fileName))
            ?? throw new InvalidDataException("Embedded default " + fileName + " is JSON null.");
    }

    /// <summary>Schema file name for a data or save file name (strings.ko.json maps to strings.ko.schema.json).</summary>
    public static string SchemaNameOf(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (!fileName.EndsWith(".json", StringComparison.Ordinal))
        {
            throw new ArgumentException("Data file names end with .json: " + fileName, nameof(fileName));
        }

        return fileName.Substring(0, fileName.Length - ".json".Length) + ".schema.json";
    }

    /// <summary>Reads an embedded schema text for a data or save file name.</summary>
    public static string ReadSchemaText(string fileName) => ReadResource("Schemas/" + SchemaNameOf(fileName));

    private static string ReadResource(string logicalName)
    {
        Assembly assembly = typeof(DataFiles).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(logicalName);
        if (stream is null)
        {
            throw new InvalidDataException("Missing embedded resource " + logicalName + ".");
        }

        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    internal static JsonSerializerOptions JsonOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
    };
}
