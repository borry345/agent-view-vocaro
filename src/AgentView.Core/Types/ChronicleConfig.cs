using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>chronicle.json: template keys per type, subtitle queue and rotation size.</summary>
public sealed record ChronicleConfig(int SchemaVersion, IReadOnlyDictionary<string, string> Templates,
                                     SubtitleConfig Subtitle, long RotateBytes, int DedupeTailLines);
