using System;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

public sealed class DesktopSizeTests
{
    [Fact]
    public void Character_size_scales_the_body_its_effects_and_the_spacing()
    {
        using var temp = new TempDirectory();
        DesktopConfig normal = GameDataLoader.Load(temp.Path).Data.Desktop;
        DesktopConfig big = normal.Sized(200);

        Assert.Equal(normal.DisplayHeight * 2, big.DisplayHeight);
        Assert.Equal(normal.EffectSize * 2, big.EffectSize);
        Assert.Equal(normal.MarkSize * 2, big.MarkSize);
        Assert.Equal(normal.CallSpacing * 2, big.CallSpacing);
        Assert.Equal(normal.TalkDistance * 2, big.TalkDistance);
        Assert.Equal(normal.WalkSpeed * 2, big.WalkSpeed);
        Assert.Equal(normal.Gravity, big.Gravity);

        // Small ones are thrown harder than big ones, by the data exponent.
        Assert.Equal(Math.Pow(2, 1.5), normal.Sized(50).Throw.Power, 6);
        Assert.Equal(Math.Pow(2, -1.5), big.Throw.Power, 6);
        Assert.Equal(new[] { 75, 100, 150, 200 }, normal.SizeOptions);
        Assert.Equal(100, new SaveSettings().DesktopSize);
    }
}
