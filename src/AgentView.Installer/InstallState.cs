using System.Collections.Generic;

namespace AgentView.Installer;

/// <summary>Shape of install_state.json (JSON keys marker, hook_cmd_path, events, installed_at_ms). Source of truth for "installed".</summary>
public sealed record InstallState(string Marker, string HookCmdPath, IReadOnlyList<string> Events, long InstalledAtMs);
