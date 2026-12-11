using System;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AgentView.Hook;

/// <summary>One permission request for the response window. Duplicates Core.Control.AskSummary (no references, R10).</summary>
internal sealed record AskRecord(
    [property: System.Text.Json.Serialization.JsonPropertyName("sid")] string Sid,
    [property: System.Text.Json.Serialization.JsonPropertyName("aid")] string? Aid,
    [property: System.Text.Json.Serialization.JsonPropertyName("tool")] string Tool,
    [property: System.Text.Json.Serialization.JsonPropertyName("ts")] long Ts,
    [property: System.Text.Json.Serialization.JsonPropertyName("summary")] string? Summary,
    [property: System.Text.Json.Serialization.JsonPropertyName("questions")] AskedQuestion[]? Questions = null);

/// <summary>One AskUserQuestion entry: the sentence and the option names.</summary>
internal sealed record AskedQuestion(
    [property: System.Text.Json.Serialization.JsonPropertyName("question")] string Question,
    [property: System.Text.Json.Serialization.JsonPropertyName("options")] string[] Options);

/// <summary>Hands a request to the running app over a local pipe of this user. No app, no wait beyond the connect limit.</summary>
internal static class AskPipe
{
    private const int ConnectMs = 200;

    /// <summary>Same rule as Core.Control.AskSummaries.PipeName: one pipe per data folder.</summary>
    internal static string Name(string rootDir)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rootDir.ToUpperInvariant()));
        return "agentview-ask-" + Convert.ToHexString(hash).Substring(0, 16);
    }

    internal static void Send(string rootDir, AskRecord record)
    {
        using var client = new NamedPipeClientStream(".", Name(rootDir), PipeDirection.Out, PipeOptions.CurrentUserOnly);
        client.Connect(ConnectMs);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(record, HookJsonContext.Default.AskRecord);
        client.Write(json, 0, json.Length);
        client.WriteByte((byte)'\n');
    }
}
