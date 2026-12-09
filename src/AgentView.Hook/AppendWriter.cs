using System;
using Microsoft.Win32.SafeHandles;

namespace AgentView.Hook;

/// <summary>
/// Plan 1 append (TECH_SPEC 2.5, 5.1): CreateFileW(FILE_APPEND_DATA, share R|W|D, OPEN_ALWAYS) and exactly one WriteFile.
/// Not wrapped in FileStream: FileStream issues positioned writes and it is unverified that an append-only handle ignores
/// that offset (M1 compares both).
/// </summary>
internal static class AppendWriter
{
    /// <summary>Appends line (already newline terminated and below 4 KB) to path; returns false when open or write fails.</summary>
    public static unsafe bool Append(string path, ReadOnlySpan<byte> line)
    {
        using SafeFileHandle handle = NativeMethods.CreateFile(
            path,
            NativeMethods.FileAppendData,
            NativeMethods.FileShareRead | NativeMethods.FileShareWrite | NativeMethods.FileShareDelete,
            IntPtr.Zero,
            NativeMethods.OpenAlways,
            NativeMethods.FileAttributeNormal,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return false;
        }

        fixed (byte* buffer = line)
        {
            bool ok = NativeMethods.WriteFile(handle, buffer, (uint)line.Length, out uint written, IntPtr.Zero);
            return ok && written == (uint)line.Length;
        }
    }
}
