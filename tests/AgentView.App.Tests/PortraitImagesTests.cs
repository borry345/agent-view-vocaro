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
            i => PortraitImages.Real(Fx.RepoRoot(), "hatsune_miku", i % 2 == 0 ? "default" : "default/../default", i % 3 == 0));

        Assert.NotNull(PortraitImages.Real(Fx.RepoRoot(), "hatsune_miku", "default", false));
    }

    [Fact]
    public void A_character_without_a_portrait_shows_the_base_one()
    {
        Assert.NotNull(PortraitImages.Of(Fx.RepoRoot(), "kagamine_rin", "default", false));
        Assert.NotNull(PortraitImages.Of(Fx.RepoRoot(), null, "default", true));
        Assert.Same(PortraitImages.Of(Fx.RepoRoot(), "kagamine_len", "default", false), PortraitImages.Of(Fx.RepoRoot(), "kagamine_rin", "default", false));
        Assert.NotSame(PortraitImages.Of(Fx.RepoRoot(), "hatsune_miku", "default", false), PortraitImages.Of(Fx.RepoRoot(), "kagamine_rin", "default", false));
    }
}
