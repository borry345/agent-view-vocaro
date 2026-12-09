using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>Production IFileProbe over System.IO. Never caches FileInfo values (F17 change detection).</summary>
public sealed class FileProbe : IFileProbe
{
    /// <summary>Returns the current length and mtime, or null when missing.</summary>
    public FileStat? Stat(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return null;
        }

        return new FileStat(info.Length, ToNs(info.LastWriteTimeUtc));
    }

    /// <summary>Returns the directory mtime, or null when missing.</summary>
    public long? DirMtimeNs(string dir)
    {
        if (!Directory.Exists(dir))
        {
            return null;
        }

        return ToNs(Directory.GetLastWriteTimeUtc(dir));
    }

    /// <summary>Lists matching files; a missing or unreadable directory yields nothing.</summary>
    public IEnumerable<string> EnumerateFiles(string dir, string pattern)
    {
        try
        {
            return Directory.Exists(dir) ? Directory.EnumerateFiles(dir, pattern).ToList() : new List<string>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new List<string>();
        }
    }

    /// <summary>Lists subdirectories; a missing or unreadable directory yields nothing.</summary>
    public IEnumerable<string> EnumerateDirectories(string dir)
    {
        try
        {
            return Directory.Exists(dir) ? Directory.EnumerateDirectories(dir).ToList() : new List<string>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new List<string>();
        }
    }

    /// <summary>Opens for reading without blocking writers or deleters.</summary>
    public Stream OpenRead(string path) =>
        new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <summary>Deletes the file; sharing violations and access errors return false.</summary>
    public bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return !File.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>mtime_ns = (utc - UnixEpoch).Ticks * 100 (F3).</summary>
    internal static long ToNs(DateTime utc) => (utc - DateTime.UnixEpoch).Ticks * 100;
}
