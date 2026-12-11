using System.IO;
using System.Linq;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>TA23-2: desktop.json is loaded with the other data files.</summary>
public sealed class DesktopDataTests
{
    [Fact]
    public void Desktop_defaults_TA23_2()
    {
        using var temp = new TempDirectory();
        var (data, issues) = GameDataLoader.Load(temp.Path);

        Assert.Empty(issues);
        Assert.Equal(30, data.Desktop.FramesPerSec);
        Assert.Equal("floor_work", data.Desktop.Motions["working"]);
        Assert.Equal(new[] { "stand", "walk", "sit", "sleep", "stretch", "hum", "hum2", "nod" }, data.Desktop.Rest.Select(r => r.Action));
        Assert.Contains(DataFiles.Desktop, DataFiles.All);
    }
}
