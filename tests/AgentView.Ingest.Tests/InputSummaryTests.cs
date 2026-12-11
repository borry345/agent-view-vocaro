using System.Text.Json;
using AgentView.Hook;
using Xunit;

namespace AgentView.Ingest.Tests;

/// <summary>R22: the one line the response window shows for a permission request.</summary>
public sealed class InputSummaryTests
{
    private static string? Make(string? tool, string input)
    {
        using JsonDocument doc = JsonDocument.Parse(input);
        return InputSummary.Make(tool, doc.RootElement);
    }

    [Fact]
    public void Commands_show_their_first_80_characters_on_one_line()
    {
        Assert.Equal("git push origin main", Make("Bash", "{\"command\":\"git push origin main\"}"));
        Assert.Equal("dir out", Make("PowerShell", "{\"command\":\"dir\\nout\"}"));
        Assert.Equal(new string('a', 80), Make("Bash", "{\"command\":\"" + new string('a', 200) + "\"}"));
        string emoji = string.Concat(System.Linq.Enumerable.Repeat("\uD83C\uDFB5", 90));
        Assert.Equal(160, Make("Bash", "{\"command\":\"" + emoji + "\"}")!.Length);
    }

    [Fact]
    public void File_tools_show_the_file_name_without_its_folder()
    {
        Assert.Equal("secret.txt", Make("Edit", "{\"file_path\":\"C:/Users/me/secret.txt\"}"));
        Assert.Equal("a.cs", Make("Write", "{\"file_path\":\"D:\\\\src\\\\a.cs\"}"));
    }

    [Fact]
    public void A_question_gives_its_sentences_and_option_names()
    {
        using JsonDocument doc = JsonDocument.Parse(
            "{\"questions\":[{\"question\":\"Which?\",\"header\":\"h\",\"options\":[{\"label\":\"src\",\"description\":\"d\"},{\"label\":\"tests\"}]}]}");

        AskedQuestion asked = Assert.Single(InputSummary.Questions("AskUserQuestion", doc.RootElement)!);

        Assert.Equal("Which?", asked.Question);
        Assert.Equal(new[] { "src", "tests" }, asked.Options);
        Assert.Null(InputSummary.Questions("Bash", doc.RootElement));
    }

    [Fact]
    public void Other_tools_and_missing_input_have_no_summary()
    {
        Assert.Null(Make("WebFetch", "{\"url\":\"https://example.com\"}"));
        Assert.Null(Make("Bash", "{}"));
        Assert.Null(Make("Bash", "[1]"));
        Assert.Null(Make(null, "{\"command\":\"x\"}"));
    }
}
