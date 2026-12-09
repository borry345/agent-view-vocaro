using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Save ingest section: applied cursors only (F3 applied-cursor rule).</summary>
public sealed class SaveIngest
{
    /// <summary>Event file cursor.</summary>
    public EventCursor? EventCursor { get; set; }

    /// <summary>Transcript cursors by sid-based key (no paths).</summary>
    public Dictionary<string, FileCursor> TranscriptCursors { get; set; } = new();

    /// <summary>Credited message ids within the dedupe window.</summary>
    public Dictionary<string, SeenIdEntry> SeenIds { get; set; } = new();

    /// <summary>Start time of the last ingest tick.</summary>
    public long LastIngestMs { get; set; }
}
