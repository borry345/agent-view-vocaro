using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AgentView.Hook;

/// <summary>Win32 declarations for the append-only writer (plan 1, TECH_SPEC 2.5).</summary>
internal static partial class NativeMethods
{
    internal const uint FileAppendData = 0x0004;
    internal const uint FileShareRead = 0x0001;
    internal const uint FileShareWrite = 0x0002;
    internal const uint FileShareDelete = 0x0004;
    internal const uint OpenAlways = 4;
    internal const uint FileAttributeNormal = 0x0080;

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [LibraryImport("kernel32.dll", EntryPoint = "WriteFile", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool WriteFile(
        SafeFileHandle file,
        byte* buffer,
        uint numberOfBytesToWrite,
        out uint numberOfBytesWritten,
        IntPtr overlapped);
}
