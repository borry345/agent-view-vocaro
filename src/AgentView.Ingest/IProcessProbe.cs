using System;

namespace AgentView.Ingest;

/// <summary>Outcome of opening a process: NotFound is proof it is gone, Denied leaves it unknown.</summary>
public enum ProbeOpen
{
    Opened,
    NotFound,
    Denied,
}

/// <summary>An open process handle; while it is held the id cannot be reused.</summary>
public interface IProcessHandle : IDisposable
{
    /// <summary>Creation time in Unix ms, rounded down (same formula as the hook).</summary>
    long CreationTimeMs { get; }

    /// <summary>True once the process has ended.</summary>
    bool HasExited { get; }
}

/// <summary>Process access seam of AgentWatch.</summary>
public interface IProcessProbe
{
    /// <summary>Opens pid; handle is set only for Opened.</summary>
    ProbeOpen Open(int pid, out IProcessHandle? handle);
}
