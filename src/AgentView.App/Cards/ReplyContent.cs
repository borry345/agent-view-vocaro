using System.Linq;
using AgentView.Core.Control;
using AgentView.Core.Types;
using Rect = AgentView.Core.Types.Rect;

namespace AgentView.App.Cards;

/// <summary>F22: gathers what the response window shows for one card from the snapshot. The rules are in ResponseModel.</summary>
internal static class ReplyContent
{
    internal static ResponseView For(SessionCard card, string? aid, BandModel model, UiText text, long nowMs)
    {
        SessionView? session = model.Sessions.FirstOrDefault(s => s.Sid == card.Sid);
        UnitStateView? unit = session?.Units.FirstOrDefault(u => u.Aid == aid);
        AskContent? ask = null;
        model.AskContents?.TryGetValue(card.Sid + "|" + aid, out ask);
        string name = card.IsNull
            ? text.Get("null.name")
            : model.Characters?.FirstOrDefault(c => c.CharId == card.CharId)?.DisplayName ?? card.Label;
        // L2 (allow / deny / option buttons) does not exist in this release; the token total is not collected per session.
        var inputs = new ResponseInputs(name, 0, ask, null, unit?.PendingTool ?? unit?.CurrentTool, false, aid is null ? null : unit);
        return ResponseModel.Build(MenuTarget.From(card), aid, inputs, nowMs);
    }
}

/// <summary>F22: the response window opens left of the card it belongs to and stays inside the work area.</summary>
internal static class ReplyPlacement
{
    internal static Rect Place(Rect card, double width, double height, Rect work, double gap)
    {
        double x = System.Math.Clamp(card.X - gap - width, work.X, System.Math.Max(work.X, work.X + work.W - width));
        double y = System.Math.Clamp(card.Y, work.Y, System.Math.Max(work.Y, work.Y + work.H - height));
        return new Rect(x, y, width, height);
    }
}
