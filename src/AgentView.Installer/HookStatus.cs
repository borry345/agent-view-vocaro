namespace AgentView.Installer;

/// <summary>R11 hook status, checked in this order by HookInstaller.CheckStatus.</summary>
public enum HookStatus
{
    Ok,
    SettingsUnreadable,
    Disabled,
    NotInstalled,
    Partial,
    ExeMissing,
    EventsDirUnwritable,
    SelftestFailed,
}
