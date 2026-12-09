using AgentView.Core.Types;

namespace AgentView.Core.Contracts;

/// <summary>Transcript source used by catch-up and live polling (implemented by Ingest.TranscriptScanner).</summary>
public interface ITranscriptSource
{
    /// <summary>Deltas and signals after the cursors; catch-up passes fullWalk true.</summary>
    ScanBatch Poll(long nowMs, bool fullWalk);

    /// <summary>Immutable copy of cursors, seen ids and LastIngestMs.</summary>
    TranscriptState ExportState();
}
