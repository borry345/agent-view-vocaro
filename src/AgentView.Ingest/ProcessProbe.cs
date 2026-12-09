using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AgentView.Ingest;

/// <summary>Win32 probe: only existence, creation time and exit are read, never names or paths (F15).</summary>
public sealed class ProcessProbe : IProcessProbe
{
    private const uint Synchronize = 0x0010_0000;
    private const uint QueryLimitedInformation = 0x1000;
    private const int ErrorInvalidParameter = 87;

    /// <inheritdoc/>
    public ProbeOpen Open(int pid, out IProcessHandle? handle)
    {
        handle = null;
        SafeProcessHandle process = OpenProcess(Synchronize | QueryLimitedInformation, false, (uint)pid);
        if (process.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            process.Dispose();
            return error == ErrorInvalidParameter ? ProbeOpen.NotFound : ProbeOpen.Denied;
        }

        if (!GetProcessTimes(process, out long created, out _, out _, out _))
        {
            process.Dispose();
            return ProbeOpen.Denied;
        }

        handle = new Handle(process, (created - 116_444_736_000_000_000L) / 10_000L);
        return ProbeOpen.Opened;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long created, out long exited, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);

    private sealed class Handle(SafeProcessHandle process, long createdMs) : IProcessHandle
    {
        public long CreationTimeMs => createdMs;

        public bool HasExited => WaitForSingleObject(process, 0) == 0;

        public void Dispose() => process.Dispose();
    }
}
