using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>TA5-1: button state and tooltip follow Engine.Preview (a fake preview here), never a UI-side rule.</summary>
public sealed class PreviewStateTests
{
    private static readonly UiText Text = new(Defaults.Strings);
    private static readonly TxResult Ok = new(true, null, 0);

    private static string S(string key) => Defaults.Strings.Strings[key];

    [Fact]
    public void ActionState_OkIsEnabledWithTheLabel_RefusedIsDisabledWithTheReasonText()
    {
        ActionState ok = ActionStates.From(Ok, Text, UiKeys.ShopBuy);
        ActionState refused = ActionStates.From(new TxResult(false, "tx.insufficient_funds", 300), Text, UiKeys.ShopBuy);
        ActionState noReason = ActionStates.From(new TxResult(false, null, 0), Text, UiKeys.ShopBuy);

        Assert.Equal(new ActionState(true, S("ui.shop.buy")), ok);
        Assert.Equal(new ActionState(false, S("tx.insufficient_funds")), refused);
        Assert.Equal(new ActionState(false, S("command.unknown")), noReason);
    }
}
