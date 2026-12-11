using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace AgentView.Hook;

/// <summary>
/// R22: the one line about a permission request. A command shows its first 80 characters, a file tool the file name only,
/// anything else nothing (the response window already names the tool). The line goes to the pipe, never to a file.
/// </summary>
internal static class InputSummary
{
    private const int MaxRunes = 80;

    internal static string? Make(string? tool, JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return tool switch
        {
            // PowerShell is the shell tool of Windows sessions.
            "Bash" or "PowerShell" => OneLine(Text(input, "command")),
            "Edit" or "Write" => OneLine(Path.GetFileName(Text(input, "file_path"))),
            _ => null,
        };
    }

    /// <summary>
    /// The questions of an AskUserQuestion request. Claude Code writes them to the transcript only after they are answered,
    /// so the hook is the one place that has them while the session waits.
    /// </summary>
    internal static AskedQuestion[]? Questions(string? tool, JsonElement input)
    {
        if (tool != "AskUserQuestion" || input.ValueKind != JsonValueKind.Object
            || !input.TryGetProperty("questions", out JsonElement list) || list.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var result = new List<AskedQuestion>();
        foreach (JsonElement question in list.EnumerateArray())
        {
            if (question.ValueKind != JsonValueKind.Object || Text(question, "question") is not { } text)
            {
                continue;
            }

            var options = new List<string>();
            if (question.TryGetProperty("options", out JsonElement choices) && choices.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement choice in choices.EnumerateArray())
                {
                    if (choice.ValueKind == JsonValueKind.Object && Text(choice, "label") is { } label)
                    {
                        options.Add(label);
                    }
                }
            }

            result.Add(new AskedQuestion(text, options.ToArray()));
        }

        return result.Count == 0 ? null : result.ToArray();
    }

    private static string? Text(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? OneLine(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var line = new StringBuilder();
        int count = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (count++ == MaxRunes)
            {
                break;
            }

            line.Append(Rune.IsControl(rune) ? " " : rune.ToString());
        }

        return line.ToString();
    }
}
