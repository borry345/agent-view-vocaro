namespace AgentView.Core.Contracts;

/// <summary>Save request seam for Core (implemented by Save.SaveScheduler).</summary>
public interface ISaveFlusher
{
    /// <summary>Marks the save dirty and starts the debounce.</summary>
    void MarkDirty(long now);

    /// <summary>Writes immediately without debounce (shutdown, before event file pruning). UI thread, synchronous.</summary>
    void FlushNow();
}
