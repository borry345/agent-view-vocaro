using AgentView.Core.Control;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class AskSummariesTests
{
    [Fact]
    public void A_summary_is_shown_only_for_the_request_it_belongs_to()
    {
        var store = new AskSummaries();
        store.Put(new AskSummary("s1", null, "Bash", 1000, "git push"));

        Assert.Equal("git push", store.For("s1", null, "Bash", 1000));
        Assert.Null(store.For("s1", "a1", "Bash", 1000));
        Assert.Null(store.For("s2", null, "Bash", 1000));
        Assert.Null(store.For("s1", null, "Edit", 1000));
        // The unit has been waiting since later: this summary is from an earlier request.
        Assert.Null(store.For("s1", null, "Bash", 5000));
    }

    [Fact]
    public void A_question_is_kept_for_the_request_it_belongs_to()
    {
        var store = new AskSummaries();
        AskSummary read = AskSummaries.Parse(
            "{\"sid\":\"s1\",\"tool\":\"AskUserQuestion\",\"ts\":1000,\"summary\":null,\"questions\":[{\"question\":\"Which?\",\"options\":[\"a\",\"b\"]}]}")!;
        store.Put(read);

        var asked = Assert.Single(store.QuestionsFor("s1", null, 1000)!);
        Assert.Equal("Which?", asked.Text);
        Assert.Equal(new[] { "a", "b" }, asked.Options);
        Assert.Null(store.QuestionsFor("s1", null, 5000));
    }

    [Fact]
    public void Pipe_lines_are_read_and_bad_ones_ignored()
    {
        AskSummary? read = AskSummaries.Parse("{\"sid\":\"s1\",\"aid\":null,\"tool\":\"Bash\",\"ts\":7,\"summary\":\"ls\"}\n");

        Assert.Equal(new AskSummary("s1", null, "Bash", 7, "ls"), read);
        Assert.Null(AskSummaries.Parse("not json"));
        Assert.Null(AskSummaries.Parse("{\"sid\":\"s1\"}"));
        Assert.Null(AskSummaries.Parse("[]"));
    }
}
