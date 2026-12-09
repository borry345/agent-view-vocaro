using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using AgentView.Core.Logging;

namespace AgentView.App;

/// <summary>
/// F14 single instance: mutex "Local\agentview-&lt;SID sha256 first 16 hex&gt;" plus a named pipe of the same name
/// (CurrentUserOnly). The second instance writes "show\n" and exits; the first instance keeps the mutex for its lifetime and
/// raises ShowRequested from a background pipe thread (the handler must marshal to the UI thread with Dispatcher.BeginInvoke).
/// Runs before the save is opened.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    /// <summary>The message the second instance sends.</summary>
    public const string ShowMessage = "show\n";

    private const string LogCategory = "Ui";
    private const int ConnectTimeoutMs = 1000;

    // Static so the GC never releases the mutex while the process lives (F14).
    private static Mutex? _held;

    private readonly string _name;
    private readonly CancellationTokenSource _stop = new();
    private Thread? _server;

    private SingleInstance(string name)
    {
        _name = name;
    }

    /// <summary>Raised on the pipe thread when another instance asked to show the band.</summary>
    public event EventHandler? ShowRequested;

    /// <summary>"agentview-" + first 16 lowercase hex chars of SHA-256(UTF-8 user SID string).</summary>
    public static string NameFor(string userSid)
    {
        ArgumentNullException.ThrowIfNull(userSid);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(userSid));
        return "agentview-" + Convert.ToHexString(hash).ToLowerInvariant()[..16];
    }

    /// <summary>Mutex name in the session-local namespace.</summary>
    public static string MutexNameFor(string name) => @"Local\" + name;

    /// <summary>True when bytes (as received from the pipe) carry the show request.</summary>
    public static bool IsShowMessage(ReadOnlySpan<byte> bytes)
    {
        string text = Encoding.UTF8.GetString(bytes);
        return text.Split('\n')[0].Trim() == "show";
    }

    /// <summary>
    /// Takes the mutex. Returns the first-instance object, or null when another instance owns it (after sending "show").
    /// A mutex abandoned by a killed instance counts as acquired (AbandonedMutexException / createdNew, measured in M21).
    /// </summary>
    public static SingleInstance? TryStart()
    {
        string sid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        string name = NameFor(sid);
        var mutex = new Mutex(initiallyOwned: true, MutexNameFor(name), out bool createdNew);
        bool owned = createdNew || TryTakeOver(mutex);
        if (!owned)
        {
            mutex.Dispose();
            SendShow(name);
            return null;
        }

        _held = mutex;
        var instance = new SingleInstance(name);
        instance.StartServer();
        return instance;
    }

    /// <summary>Stops the pipe server and releases the mutex.</summary>
    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            _held?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned by this thread any more; the OS releases it at exit.
        }

        _held?.Dispose();
        _held = null;
        _stop.Dispose();
    }

    private static bool TryTakeOver(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Previous instance left the mutex abandoned; continuing as first instance.");
            return true;
        }
    }

    private static void SendShow(string name)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(ConnectTimeoutMs);
            byte[] bytes = Encoding.UTF8.GetBytes(ShowMessage);
            client.Write(bytes, 0, bytes.Length);
            client.Flush();
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // F14: a failed connection also ends the second instance.
        }
    }

    private void StartServer()
    {
        _server = new Thread(ServeLoop) { IsBackground = true, Name = "agentview-single-instance" };
        _server.Start();
    }

    private void ServeLoop()
    {
        CancellationToken token = _stop.Token;
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(_name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                                                             PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                server.WaitForConnectionAsync(token).GetAwaiter().GetResult();
                var buffer = new byte[64];
                int read = server.ReadAsync(buffer, token).AsTask().GetAwaiter().GetResult();
                if (read > 0 && IsShowMessage(buffer.AsSpan(0, read)))
                {
                    ShowRequested?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (IOException ex)
            {
                AppLog.Write(LogLevel.Warn, LogCategory, "Single instance pipe error: " + ex.Message);
                if (token.WaitHandle.WaitOne(1000))
                {
                    return;
                }
            }
        }
    }
}
