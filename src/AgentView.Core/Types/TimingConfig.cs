namespace AgentView.Core.Types;

/// <summary>timing.json: game day, humming, off-duty threshold T, overlay, gap, grace, polling, ingest and save timing.</summary>
public sealed record TimingConfig(int SchemaVersion, int GameDayHours, int HummingMin, int OffDutyThresholdMin,
                                  int OffDutyCardMin, int GapThresholdSec, int PostStopGraceSec, PollConfig Poll,
                                  IngestTiming Ingest, SaveTiming Save, int CompleteEffectSec = 0, int ResponseWindowSec = 0,
                                  int HandshakeWaitSec = 0, int ActivityMatchSec = 0, int PeekPeriodSec = 0, int PeekShowSec = 0);
