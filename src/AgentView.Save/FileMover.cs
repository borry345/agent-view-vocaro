using System.IO;

namespace AgentView.Save;

/// <summary>Production mover: the only call site of File.Move(source, destination, overwrite: true) (5th revision #7).</summary>
public sealed class FileMover : IFileMover
{
    /// <summary>Moves source over destination (MoveFileEx with replace semantics).</summary>
    public void Move(string source, string destination) => File.Move(source, destination, overwrite: true);
}
