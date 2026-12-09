namespace AgentView.Installer;

/// <summary>Result of Install/Uninstall: ReasonKey is a strings.ko.json key when Ok is false; BackupPath is set when a backup was written.</summary>
public sealed record InstallResult(bool Ok, string? ReasonKey, string? BackupPath);
