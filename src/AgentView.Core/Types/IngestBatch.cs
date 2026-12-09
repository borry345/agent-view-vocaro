using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One worker batch with immutable cursor snapshots taken right after it was consumed (null = unchanged).</summary>
public sealed record IngestBatch(ScanBatch Scan, IReadOnlyList<HookEvent> Events,
                                 EventCursor? EventCursorAfter, TranscriptState? TranscriptAfter,
                                 IReadOnlyList<AgentExit>? AgentExits = null, bool EventPolled = false);
