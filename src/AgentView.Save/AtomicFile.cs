using System;
using System.IO;
using System.Threading;

namespace AgentView.Save;

/// <summary>Atomic file replacement: write tmp, flush to disk, move over the target with short retries (F14, N21).</summary>
public static class AtomicFile
{
    /// <summary>
    /// Writes content to path through "path.tmp". retries is the total number of move attempts; IOException and
    /// UnauthorizedAccessException are retried after retryMs. Returns false when every attempt failed (target unchanged).
    /// </summary>
    public static bool Write(string path, ReadOnlySpan<byte> content, IFileMover mover, int retries = 5, int retryMs = 100)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(mover);
        if (retries < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(retries), "At least one attempt is required.");
        }

        string tmp = path + ".tmp";
        try
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);
                stream.Flush(flushToDisk: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(tmp);
            return false;
        }

        for (int attempt = 1; attempt <= retries; attempt++)
        {
            try
            {
                mover.Move(tmp, path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt < retries && retryMs > 0)
                {
                    Thread.Sleep(retryMs);
                }
            }
        }

        TryDelete(tmp);
        return false;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover tmp file is overwritten by the next write.
        }
    }
}
