using Xunit;

// Tests touch process-wide static state (AppLog destination, the once-per-process saturation flag of Economy), so classes
// run one at a time as in Base.Tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
