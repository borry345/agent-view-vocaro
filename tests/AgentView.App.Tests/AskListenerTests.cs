using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using AgentView.Core.Control;
using Xunit;

namespace AgentView.App.Tests;

public sealed class AskListenerTests
{
    [Fact]
    public void Lines_sent_to_the_pipe_are_handed_on()
    {
        string name = "agentview-ask-test-" + Guid.NewGuid().ToString("N");
        using var arrived = new SemaphoreSlim(0);
        AskSummary? last = null;
        using var listener = new AskListener(name, a =>
        {
            last = a;
            arrived.Release();
        });

        for (int i = 0; i < 2; i++)
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(5000);
            byte[] line = Encoding.UTF8.GetBytes("{\"sid\":\"s1\",\"tool\":\"Bash\",\"ts\":" + i + ",\"summary\":\"ls\"}\n");
            client.Write(line, 0, line.Length);
            client.Dispose();
            Assert.True(arrived.Wait(TimeSpan.FromSeconds(10)));
            Assert.Equal(i, last!.Ts);
        }
    }
}
