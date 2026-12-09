namespace AgentView.Installer;

/// <summary>How the hook exe path is chosen: Release = install folder, Dev = configured build output folder (F16).</summary>
public enum RunMode
{
    Release,
    Dev,
}
