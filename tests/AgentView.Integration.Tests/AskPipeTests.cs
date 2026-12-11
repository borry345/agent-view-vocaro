using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AgentView.Core.Control;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Integration.Tests;

/// <summary>F15 extension 2: the real hook exe sends the summary over the pipe and never writes it to a file.</summary>
public sealed class AskPipeTests
{
    [Fact]
    public async Task A_permission_request_sends_its_summary_by_pipe_onlyAsync()
    {
        using var temp = new TempDirectory();
        string root = Path.Combine(temp.Path, "agentview");
        using var server = new NamedPipeServerStream(AskSummaries.PipeName(root), PipeDirection.In, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Task<string> line = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync(stop.Token);
            using var reader = new StreamReader(server, Encoding.UTF8);
            return await reader.ReadToEndAsync(stop.Token);
        });

        byte[] stdin = Encoding.UTF8.GetBytes(
            "{\"session_id\":\"s1\",\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"echo MARKER-123\"}}");
        string exe = Path.Combine(HookExe.Directory, HookExe.FileName);
        Assert.Equal(0, HookExe.Run(exe, new[] { "--event", "PermissionRequest" }, stdin, temp.Path, TimeSpan.FromSeconds(20)));

        AskSummary sent = Assert.IsType<AskSummary>(AskSummaries.Parse(await line));
        Assert.Equal(("s1", "Bash", "echo MARKER-123"), (sent.Sid, sent.Tool, sent.Summary));
        string events = string.Concat(Directory.GetFiles(Path.Combine(root, "events")).Select(File.ReadAllText));
        Assert.Contains("PermissionRequest", events);
        Assert.DoesNotContain("MARKER-123", events);
    }

    [Fact]
    public async Task A_question_sends_its_words_by_pipe_onlyAsync()
    {
        using var temp = new TempDirectory();
        string root = Path.Combine(temp.Path, "agentview");
        using var server = new NamedPipeServerStream(AskSummaries.PipeName(root), PipeDirection.In, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Task<string> line = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync(stop.Token);
            using var reader = new StreamReader(server, Encoding.UTF8);
            return await reader.ReadToEndAsync(stop.Token);
        });

        byte[] stdin = Encoding.UTF8.GetBytes(
            "{\"session_id\":\"s1\",\"tool_name\":\"AskUserQuestion\",\"tool_input\":{\"questions\":[{\"question\":\"MARKER-123?\",\"options\":[{\"label\":\"yes\"}]}]}}");
        string exe = Path.Combine(HookExe.Directory, HookExe.FileName);
        Assert.Equal(0, HookExe.Run(exe, new[] { "--event", "PermissionRequest" }, stdin, temp.Path, TimeSpan.FromSeconds(20)));

        AskSummary sent = Assert.IsType<AskSummary>(AskSummaries.Parse(await line));
        Assert.Equal("MARKER-123?", Assert.Single(sent.Questions!).Text);
        string events = string.Concat(Directory.GetFiles(Path.Combine(root, "events")).Select(File.ReadAllText));
        Assert.Contains("PermissionRequest", events);
        Assert.DoesNotContain("MARKER-123", events);
    }
}
