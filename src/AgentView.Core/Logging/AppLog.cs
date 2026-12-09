using System.Globalization;
using System.IO;
using System.Text;
using System;
using AgentView.Core.Time;

namespace AgentView.Core.Logging;

/// <summary>Application log (CODING_GUIDE 5): one line per entry, time from the injected clock, 1 MB x 3 files rotation.</summary>
public static class AppLog
{
    /// <summary>Rotation threshold per file.</summary>
    public const long MaxFileBytes = 1024 * 1024;

    /// <summary>Number of files kept (app.log, app.log.1, app.log.2).</summary>
    public const int FileCount = 3;

    /// <summary>Current log file name.</summary>
    public const string FileName = "app.log";

    private static readonly object Gate = new();
    private static string? _logDir;
    private static IClockSource? _clock;

    /// <summary>Sets the log directory and clock; entries written before Init are dropped.</summary>
    public static void Init(string logDir, IClockSource clock)
    {
        ArgumentException.ThrowIfNullOrEmpty(logDir);
        ArgumentNullException.ThrowIfNull(clock);
        lock (Gate)
        {
            Directory.CreateDirectory(logDir);
            _logDir = logDir;
            _clock = clock;
        }
    }

    /// <summary>Appends "[time] [LEVEL] [category] message". Never throws on I/O failure. Callers must not pass paths, cwd or secrets.</summary>
    public static void Write(LogLevel level, string category, string message)
    {
        lock (Gate)
        {
            if (_logDir is null || _clock is null)
            {
                return;
            }

            string line = FormatLine(_clock.WallMs(), level, category, message);
            byte[] bytes = Encoding.UTF8.GetBytes(line);
            try
            {
                string path = Path.Combine(_logDir, FileName);
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 0 && info.Length + bytes.Length > MaxFileBytes)
                {
                    Rotate(_logDir);
                }

                using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                stream.Write(bytes, 0, bytes.Length);
            }
            catch (IOException)
            {
                // Logging must never take the app down; the entry is dropped.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above.
            }
        }
    }

    internal static string FormatLine(long wallMs, LogLevel level, string category, string message)
    {
        string time = DateTimeOffset.FromUnixTimeMilliseconds(wallMs).UtcDateTime
            .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        string levelText = level switch
        {
            LogLevel.Info => "INFO",
            LogLevel.Warn => "WARN",
            _ => "ERROR",
        };
        string flat = (message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
        return "[" + time + "] [" + levelText + "] [" + category + "] " + flat + "\r\n";
    }

    internal static void ResetForTests()
    {
        lock (Gate)
        {
            _logDir = null;
            _clock = null;
        }
    }

    private static void Rotate(string dir)
    {
        string oldest = Path.Combine(dir, FileName + "." + (FileCount - 1).ToString(CultureInfo.InvariantCulture));
        if (File.Exists(oldest))
        {
            File.Delete(oldest);
        }

        for (int i = FileCount - 2; i >= 1; i--)
        {
            string from = Path.Combine(dir, FileName + "." + i.ToString(CultureInfo.InvariantCulture));
            string to = Path.Combine(dir, FileName + "." + (i + 1).ToString(CultureInfo.InvariantCulture));
            if (File.Exists(from))
            {
                File.Move(from, to);
            }
        }

        File.Move(Path.Combine(dir, FileName), Path.Combine(dir, FileName + ".1"));
    }
}
