namespace AgentView.Core.Issues;

/// <summary>What the user can do about an issue.</summary>
public enum IssueAction
{
    /// <summary>Open the folder.</summary>
    OpenFolder,

    /// <summary>Try the save again now.</summary>
    Retry,

    /// <summary>Disable the user's file so the built-in one is used.</summary>
    RestoreDefault,

    /// <summary>Install the hooks again.</summary>
    ReinstallHooks,

    /// <summary>Open the settings window.</summary>
    OpenSettings,
}
