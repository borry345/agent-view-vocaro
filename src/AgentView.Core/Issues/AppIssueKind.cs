namespace AgentView.Core.Issues;

/// <summary>Kinds of app issue (R43); data spelling data_file, save_load, save_write, hook_silent.</summary>
public enum AppIssueKind
{
    /// <summary>A user data file did not load.</summary>
    DataFile,

    /// <summary>The save was restored from a backup or started fresh.</summary>
    SaveLoad,

    /// <summary>Writing the save failed.</summary>
    SaveWrite,

    /// <summary>The hooks are broken or are not being called.</summary>
    HookSilent,
}
