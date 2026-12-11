using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AgentView.Core.Control;
using AgentView.Core.Logging;

namespace AgentView.App;

/// <summary>
/// Receives permission request summaries from the hook (F15 extension 2): a pipe of this user only, one line per
/// connection. Raised on a pool thread. Nothing of a line is logged.
/// </summary>
internal sealed class AskListener : IDisposable
{
    // A question with its options can be several KB.
    private const int MaxBytes = 65536;

    private readonly CancellationTokenSource _stop = new();

    internal AskListener(string pipeName, Action<AskSummary> received)
    {
        CancellationToken token = _stop.Token;
        _ = Task.Run(() => ServeAsync(pipeName, received, token), token);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    private static async Task ServeAsync(string name, Action<AskSummary> received, CancellationToken token)
    {
        var buffer = new byte[MaxBytes];
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(token).ConfigureAwait(false);
                int length = 0;
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
                limit.CancelAfter(TimeSpan.FromSeconds(1));
                int read;
                while (length < MaxBytes
                       && (read = await server.ReadAsync(buffer.AsMemory(length), limit.Token).ConfigureAwait(false)) > 0)
                {
                    length += read;
                }

                if (AskSummaries.Parse(Encoding.UTF8.GetString(buffer, 0, length)) is { } ask)
                {
                    received(ask);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopping, or a client that never finished its line: take the next one.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Write(LogLevel.Warn, "Ui", "Ask pipe: " + ex.GetType().Name + ".");
                await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}
