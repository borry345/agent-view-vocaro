namespace AgentView.Core.Types;

/// <summary>timing.json: game day, humming, off-duty threshold T, overlay, gap, grace, polling, ingest and save timing.</summary>
public sealed record TimingConfig(int SchemaVersion, int GameDayHours, int HummingMin, int OffDutyThresholdMin,
                                  int OffDutyOverlayMin, int GapThresholdSec, int PostStopGraceSec, PollConfig Poll,
                                  IngestTiming Ingest, SaveTiming Save);
