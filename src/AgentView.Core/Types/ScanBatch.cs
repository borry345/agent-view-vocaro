using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Result of one transcript poll: deltas, signals, first-seen cwd per sid and runtime-only headless flags.</summary>
public sealed record ScanBatch(IReadOnlyList<TokenDelta> Deltas, IReadOnlyList<TranscriptSignal> Signals,
                               IReadOnlyDictionary<string, string> CwdSeen,
                               IReadOnlyDictionary<string, bool> Headless,
                               IReadOnlyList<AskContent>? AskContents = null,
                               IReadOnlyList<ParseFault>? Faults = null,
                               IReadOnlyList<TranscriptStart>? Starts = null);
