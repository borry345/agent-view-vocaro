using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>
/// Read-only view of one session for UI and simulation. DisplayState is the state to show (R1: main humming with a working
/// sub unit shows working); null means the same as MainState. It is appended last to keep existing callers compiling.
/// </summary>
public sealed record SessionView(string Sid, string? Cwd, UnitState MainState, long LastEventTs,
                                 IReadOnlyList<UnitStateView> Units, bool Headless, UnitState? DisplayState = null,
                                 int? HostPid = null, bool SubagentWait = false, bool Error = false, string? SessionTitle = null,
                                 IReadOnlyList<DoneSubagentView>? DoneSubagents = null, long? FirstHookTs = null);
