using System.Threading.Tasks;
using AgentView.App.Cards;
using Xunit;

namespace AgentView.App.Tests;

public sealed class PortraitImagesTests
{
    [Fact]
    public void Cache_survives_concurrent_threads()
    {
        // Every skin name is a new cache key of the same missing-or-fallback file, so the cache keeps growing under contention.
        Parallel.For(0, 4000, new ParallelOptions { MaxDegreeOfParallelism = 16 },
            i => PortraitImages.Real(Fx.RepoRoot(), "miku", i % 2 == 0 ? "default" : "default/../default", i % 3 == 0));

        Assert.NotNull(PortraitImages.Real(Fx.RepoRoot(), "miku", "default", false));
    }
}
