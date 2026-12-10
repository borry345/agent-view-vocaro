using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AgentView.Hook;

/// <summary>Collects host_pid and the parent chain from one Toolhelp snapshot (5a R27, R42).</summary>
internal static unsafe class ProcessSnapshot
{
    public static (int? HostPid, long?[][]? Ancestors) Collect()
    {
        Dictionary<int, int> parentOf = ParentTable();
        int self = Environment.ProcessId;
        int? shell = null;
        IntPtr shellWindow = NativeMethods.GetShellWindow();
        if (shellWindow != IntPtr.Zero)
        {
            shell = OwnerOf(shellWindow);
        }

        List<int> parents = ProcessChain.Parents(self, parentOf);
        int? host = ProcessChain.SelectHost(parents, WindowOwners(), shell)
                    ?? ProcessChain.SelectConsoleHost(parents, ConsoleOwnerOf, shell);
        long? selfCtMs = CreationMs(self);
        long?[][]? ancestors = selfCtMs is null
            ? null
            : ProcessChain.Walk(self, selfCtMs.Value, parentOf, CreationMs, host, ProcessChain.MaxDepth);
        return (host, ancestors);
    }

    private static Dictionary<int, int> ParentTable()
    {
        var table = new Dictionary<int, int>();
        using SafeFileHandle snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.SnapProcess, 0);
        if (snapshot.IsInvalid)
        {
            return table;
        }

        var entry = default(NativeMethods.ProcessEntry);
        entry.Size = (uint)sizeof(NativeMethods.ProcessEntry);
        for (bool more = NativeMethods.Process32First(snapshot, &entry); more; more = NativeMethods.Process32Next(snapshot, &entry))
        {
            table[(int)entry.ProcessId] = (int)entry.ParentProcessId;
        }

        return table;
    }

    private static long? CreationMs(int pid)
    {
        using SafeProcessHandle process = NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, false, (uint)pid);
        if (process.IsInvalid || !NativeMethods.GetProcessTimes(process, out long created, out _, out _, out _))
        {
            return null;
        }

        return ProcessChain.ToUnixMs(created);
    }

    private static HashSet<int> WindowOwners()
    {
        var owners = new HashSet<int>();
        GCHandle handle = GCHandle.Alloc(owners);
        try
        {
            NativeMethods.EnumWindows(&CollectOwner, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return owners;
    }

    [UnmanagedCallersOnly]
    private static int CollectOwner(IntPtr window, IntPtr state)
    {
        if (NativeMethods.IsWindowVisible(window) && NativeMethods.GetWindow(window, NativeMethods.GwOwner) == IntPtr.Zero
            && GCHandle.FromIntPtr(state).Target is HashSet<int> owners && OwnerOf(window) is int pid)
        {
            owners.Add(pid);
        }

        return 1;
    }

    private static int? OwnerOf(IntPtr window)
    {
        _ = NativeMethods.GetWindowThreadProcessId(window, out uint pid);
        return pid == 0 ? null : (int)pid;
    }

    private static int? ConsoleOwnerOf(int pid)
    {
        // The hook may have a hidden console of its own, and a process can be attached to only one.
        _ = NativeMethods.FreeConsole();
        if (!NativeMethods.AttachConsole((uint)pid))
        {
            return null;
        }

        try
        {
            // Under a pseudo console this is a stand-in window; its root owner is the terminal window.
            IntPtr console = NativeMethods.GetConsoleWindow();
            IntPtr root = console == IntPtr.Zero ? IntPtr.Zero : NativeMethods.GetAncestor(console, NativeMethods.GaRootOwner);
            return root != IntPtr.Zero && NativeMethods.IsWindowVisible(root) ? OwnerOf(root) : null;
        }
        finally
        {
            NativeMethods.FreeConsole();
        }
    }
}
