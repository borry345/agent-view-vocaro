using AgentView.Core.Assign;
using Xunit;

namespace AgentView.Sessions.Tests;

/// <summary>R8 folder key and label, R9 unit instance ids. Absolute paths only (GetFullPath depends on the current directory).</summary>
public sealed class FolderKeysTests
{
    [Theory]
    [InlineData(@"C:\Work\Proj", @"c:\work\proj")]
    [InlineData(@"C:\Work\Proj\", @"c:\work\proj")]
    [InlineData(@"C:/Work/Proj/", @"c:\work\proj")]
    [InlineData(@"C:\Work\.\Other\..\Proj", @"c:\work\proj")]
    [InlineData(@"C:\", @"c:\")]
    public void CwdKey_NormalizesAbsolutePaths_R8(string cwd, string expected)
    {
        Assert.Equal(expected, FolderKeys.CwdKey(cwd));
    }

    [Fact]
    public void CwdKey_NotFullyQualified_IsNotExpanded()
    {
        Assert.Equal(@"rel\dir", FolderKeys.CwdKey("Rel/Dir/"));
        Assert.Equal(string.Empty, FolderKeys.CwdKey(string.Empty));
    }

    [Theory]
    [InlineData(@"C:\Work\MyProj", "MyProj")]
    [InlineData(@"C:\Work\MyProj\", "MyProj")]
    [InlineData(@"C:/Work/MyProj", "MyProj")]
    public void FolderLabel_IsLastElementOfOriginal(string cwd, string expected)
    {
        Assert.Equal(expected, FolderKeys.FolderLabel(cwd));
    }

    [Fact]
    public void UnitIds_MainAndSub_R9()
    {
        Assert.Equal("abc#m3", UnitIds.MainInstanceId("abc", 3));
        Assert.Equal("abc#ax9", UnitIds.SubInstanceId("abc", "x9"));
    }
}
