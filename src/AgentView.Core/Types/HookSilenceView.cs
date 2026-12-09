namespace AgentView.Core.Types;

/// <summary>What the hook-silence monitor currently reports (R46): a failed session handshake, a failed activity match, and whether
/// a session that started before the hooks were installed is running (it needs a restart to show up). Carries no session ids (R12).</summary>
public sealed record HookSilenceView(bool Handshake, bool Activity, bool PreInstallHint);
