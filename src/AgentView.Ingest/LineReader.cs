using System;
using System.Collections.Generic;
using System.IO;
using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>R4 single owner: byte offset cursor that consumes complete lines only (up to the last '\n').</summary>
public static class LineReader
{
    private static readonly IReadOnlyList<ReadOnlyMemory<byte>> NoLines = Array.Empty<ReadOnlyMemory<byte>>();

    /// <summary>
    /// Reads the complete lines after cursor.Offset. An unchanged (size, mtime_ns) pair returns without opening the file;
    /// a missing file returns the cursor unchanged; a file shorter than the offset is treated as rewritten and read from 0.
    /// A trailing line without '\n' is left for the next call. Lines exclude the '\n' and a preceding '\r'; empty lines are
    /// dropped.
    /// </summary>
    public static (IReadOnlyList<ReadOnlyMemory<byte>> Lines, FileCursor Next) ReadNewLines(string path, FileCursor cursor, IFileProbe fs)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        ArgumentNullException.ThrowIfNull(fs);
        FileStat? stat = fs.Stat(path);
        if (stat is null)
        {
            return (NoLines, cursor);
        }

        return ReadNewLines(path, cursor, fs, stat);
    }

    /// <summary>Same as ReadNewLines with a stat the caller already fetched (avoids a second stat per poll).</summary>
    internal static (IReadOnlyList<ReadOnlyMemory<byte>> Lines, FileCursor Next) ReadNewLines(string path, FileCursor cursor, IFileProbe fs, FileStat stat)
    {
        if (stat.Length == cursor.Size && stat.MtimeNs == cursor.MtimeNs)
        {
            return (NoLines, cursor);
        }

        long offset = stat.Length < cursor.Offset ? 0 : cursor.Offset;
        long available = stat.Length - offset;
        if (available <= 0)
        {
            return (NoLines, new FileCursor(offset, stat.Length, stat.MtimeNs));
        }

        byte[] buffer = ReadRange(fs, path, offset, available);
        int last = Array.LastIndexOf(buffer, (byte)'\n');
        if (last < 0)
        {
            return (NoLines, new FileCursor(offset, stat.Length, stat.MtimeNs));
        }

        return (Split(buffer, last), new FileCursor(offset + last + 1, stat.Length, stat.MtimeNs));
    }

    /// <summary>Offset just after the last '\n' of a file (baseline, K3/R5); 0 when there is none or the file is missing.</summary>
    public static long LastNewlineEnd(string path, IFileProbe fs)
    {
        ArgumentNullException.ThrowIfNull(fs);
        FileStat? stat = fs.Stat(path);
        if (stat is null || stat.Length == 0)
        {
            return 0;
        }

        const int Chunk = 64 * 1024;
        using Stream stream = fs.OpenRead(path);
        long end = Math.Min(stat.Length, stream.Length);
        byte[] buffer = new byte[Chunk];
        while (end > 0)
        {
            long start = Math.Max(0, end - Chunk);
            int length = (int)(end - start);
            stream.Seek(start, SeekOrigin.Begin);
            stream.ReadExactly(buffer, 0, length);
            int index = Array.LastIndexOf(buffer, (byte)'\n', length - 1, length);
            if (index >= 0)
            {
                return start + index + 1;
            }

            end = start;
        }

        return 0;
    }

    /// <summary>Complete lines within the first limit bytes of a file (replay up to a cursor); empty when missing.</summary>
    internal static IReadOnlyList<ReadOnlyMemory<byte>> ReadPrefixLines(string path, long limit, IFileProbe fs)
    {
        FileStat? stat = fs.Stat(path);
        long count = stat is null ? 0 : Math.Min(limit, stat.Length);
        if (count <= 0)
        {
            return NoLines;
        }

        byte[] buffer = ReadRange(fs, path, 0, count);
        int last = Array.LastIndexOf(buffer, (byte)'\n');
        return last < 0 ? NoLines : Split(buffer, last);
    }

    private static byte[] ReadRange(IFileProbe fs, string path, long offset, long count)
    {
        using Stream stream = fs.OpenRead(path);
        stream.Seek(offset, SeekOrigin.Begin);
        if (count > int.MaxValue)
        {
            count = int.MaxValue;
        }

        byte[] buffer = new byte[count];
        int read = 0;
        while (read < buffer.Length)
        {
            int n = stream.Read(buffer, read, buffer.Length - read);
            if (n == 0)
            {
                break;
            }

            read += n;
        }

        if (read < buffer.Length)
        {
            Array.Resize(ref buffer, read);
        }

        return buffer;
    }

    private static List<ReadOnlyMemory<byte>> Split(byte[] buffer, int lastNewline)
    {
        var lines = new List<ReadOnlyMemory<byte>>();
        int start = 0;
        for (int i = 0; i <= lastNewline; i++)
        {
            if (buffer[i] != (byte)'\n')
            {
                continue;
            }

            int end = i;
            if (end > start && buffer[end - 1] == (byte)'\r')
            {
                end--;
            }

            if (end > start)
            {
                lines.Add(new ReadOnlyMemory<byte>(buffer, start, end - start));
            }

            start = i + 1;
        }

        return lines;
    }
}
