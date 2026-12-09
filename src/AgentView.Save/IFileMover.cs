namespace AgentView.Save;

/// <summary>File move seam for atomic replacement (TA14-3); the production implementation is FileMover.</summary>
public interface IFileMover
{
    /// <summary>Moves source to destination, replacing destination if it exists.</summary>
    void Move(string source, string destination);
}
