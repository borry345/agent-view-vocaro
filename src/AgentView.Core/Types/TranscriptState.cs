using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Immutable copy of transcript cursors, seen ids and last ingest time (save ingest section).</summary>
public sealed record TranscriptState(IReadOnlyDictionary<string, FileCursor> Cursors,
                                     IReadOnlyDictionary<string, SeenIdEntry> SeenIds, long LastIngestMs);
