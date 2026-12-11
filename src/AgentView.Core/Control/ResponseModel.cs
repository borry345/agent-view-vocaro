using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Control;

/// <summary>F22: content of the response window. Pure; the App rebuilds it on every snapshot while the window is open.</summary>
public static class ResponseModel
{
    private const int SidPrefix = 8;

    /// <summary>
    /// Builds the window for the request of unit <paramref name="aid"/> (null = main). Priority of states: OffDuty, Handled, Expired, Live.
    /// Allow, deny and option buttons exist only while Live and L2 is available; the terminal button is always the way out.
    /// </summary>
    public static ResponseView Build(MenuTarget target, string? aid, ResponseInputs inputs, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(inputs);
        UnitStateView? unit = aid is null ? null : inputs.Requester;
        string sid = target.Sid ?? string.Empty;

        UnitState? kindState = unit?.State ?? target.State;
        string kind = kindState == UnitState.Permission ? "permission" : "ask";
        bool calling = aid is null
            ? target.Calling && target.CallAid is null
            : unit?.State is UnitState.Asking or UnitState.Permission;

        ResponseState state;
        if (target.OffDuty)
        {
            state = ResponseState.OffDuty;
        }
        else if (!calling)
        {
            state = ResponseState.Handled;
        }
        else if (inputs.Pending is { } p && nowMs >= p.DeadlineMs)
        {
            state = ResponseState.Expired;
        }
        else
        {
            state = ResponseState.Live;
        }

        long since = unit?.StateSinceTs ?? target.StateSinceMs;
        AskContent? ask = inputs.Ask ?? inputs.Pending?.Ask;
        AskQuestion? question = ask?.Questions.FirstOrDefault();
        IReadOnlyList<string> options = question?.Options ?? Array.Empty<string>();

        var buttons = new List<ResponseButton>();
        bool terminalOk = target.HostPid is not null && state != ResponseState.OffDuty;
        if (state == ResponseState.Live && inputs.L2Available)
        {
            if (kind == "permission")
            {
                buttons.Add(new ResponseButton("allow", true));
                buttons.Add(new ResponseButton("deny", true));
            }
            else
            {
                for (int i = 0; i < options.Count; i++)
                {
                    buttons.Add(new ResponseButton("option:" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), true));
                }
            }
        }

        buttons.Add(new ResponseButton(kind == "permission" ? "terminal" : "answer_in_terminal", terminalOk));
        if (state == ResponseState.Expired || state == ResponseState.Handled)
        {
            buttons = new List<ResponseButton> { new("terminal", terminalOk) };
        }

        if (state == ResponseState.OffDuty)
        {
            buttons = buttons.Select(b => b with { Enabled = false }).ToList();
        }

        return new ResponseView(state, inputs.DisplayName ?? string.Empty, target.IsNull, target.FolderLabel,
            Math.Max(0, (nowMs - since) / 60_000), sid.Length <= SidPrefix ? sid : sid.Substring(0, SidPrefix), sid, inputs.SessionTokens,
            unit?.AgentType, unit?.UnitNumber, kind, inputs.PendingTool ?? inputs.Pending?.Tool, inputs.Summary ?? inputs.Pending?.Summary, question?.Text, options,
            buttons, state switch { ResponseState.Expired => "ui.response.expired", ResponseState.Handled => "ui.response.handled", _ => null },
            inputs.Pending?.DeadlineMs)
        {
            MoreQuestions = ask?.Questions.Skip(1).ToList() ?? new List<AskQuestion>(),
        };
    }
}
