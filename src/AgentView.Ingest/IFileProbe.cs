using System.Collections.Generic;
using System.IO;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>File system seam for ingest (TA1-11, TA17-1); production implementation is FileProbe.</summary>
public interface IFileProbe
{
    /// <summary>Fresh length and mtime (ns since epoch) of a file, or null when it does not exist.</summary>
    FileStat? Stat(string path);

    /// <summary>Directory mtime in ns since epoch, or null when the directory does not exist.</summary>
    long? DirMtimeNs(string dir);

    /// <summary>Files directly in dir matching pattern; empty when dir does not exist.</summary>
    IEnumerable<string> EnumerateFiles(string dir, string pattern);

    /// <summary>Immediate subdirectories of dir; empty when dir does not exist.</summary>
    IEnumerable<string> EnumerateDirectories(string dir);

    /// <summary>Opens a file for reading with FileShare.ReadWrite | FileShare.Delete.</summary>
    Stream OpenRead(string path);

    /// <summary>Deletes a file; returns false instead of throwing on IOException or UnauthorizedAccessException.</summary>
    bool TryDelete(string path);
}
