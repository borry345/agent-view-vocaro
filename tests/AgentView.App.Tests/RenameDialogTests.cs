using AgentView.App.Dialogs;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>F9 ③: the rename window takes a name the rule allows and shows the reason for one it refuses.</summary>
public sealed class RenameDialogTests
{
    [Fact]
    public void A_refused_name_shows_the_reason_and_an_allowed_one_is_taken() => DesktopBodyTests.Sta(() =>
    {
        var dialog = new RenameDialog(new UiText(Fx.Defaults.Strings), "미쿠", typed => typed.Trim().Length == 0 ? "이름을 한 글자 이상 입력해 주세요." : null);
        Assert.Equal("이름 바꾸기", dialog.Title);
        Assert.Equal("미쿠", dialog.Input);

        dialog.Input = "   ";
        Assert.False(dialog.Accept());
        Assert.Equal("이름을 한 글자 이상 입력해 주세요.", dialog.Error);
        Assert.Null(dialog.NewName);

        dialog.Input = "네기";
        Assert.True(dialog.Accept());
        Assert.Null(dialog.Error);
        Assert.Equal("네기", dialog.NewName);
        dialog.Close();
    });
}
