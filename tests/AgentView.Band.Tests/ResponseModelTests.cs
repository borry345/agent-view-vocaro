using System.Linq;
using AgentView.Core.Control;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>F22 response window model: header, body, buttons and the Live / Expired / Handled / OffDuty states.</summary>
public sealed class ResponseModelTests
{
    private const long Now = 100_000;

    private static MenuTarget Target(UnitState state = UnitState.Permission, string? callAid = null, int? pid = 9, bool isNull = false) =>
        MenuTarget.From(Card("0123456789ab", state, 40_000, isNull: isNull) with
        {
            Calling = state is UnitState.Asking or UnitState.Permission,
            CallAid = callAid,
            HostPid = pid,
            FolderLabel = "proj",
        });

    private static ResponseInputs Inputs(AskContent? ask = null, PendingDecision? pending = null, string? tool = "Bash", bool l2 = true,
                                         UnitStateView? requester = null, string? name = "미쿠") =>
        new(name, 5000, ask, pending, tool, l2, requester);

    private static PendingDecision Pend(long deadline) => new("r1", "0123456789ab", null, "permission", "Bash", "ls -la", null, deadline);

    [Fact]
    public void Permission_main_request_header_body_and_buttons()
    {
        ResponseView v = ResponseModel.Build(Target(), null, Inputs(pending: Pend(Now + 5000)), Now);
        Assert.Equal(ResponseState.Live, v.State);
        Assert.Equal("미쿠", v.Name);
        Assert.Equal("proj", v.Folder);
        Assert.Equal(1, v.StayMinutes);
        Assert.Equal("01234567", v.SidShort);
        Assert.Equal("0123456789ab", v.Sid);
        Assert.Equal(5000, v.SessionTokens);
        Assert.Null(v.Requester);
        Assert.Equal("permission", v.Kind);
        Assert.Equal("Bash", v.Tool);
        Assert.Equal("ls -la", v.Summary);
        Assert.Equal(new[] { "allow", "deny", "terminal" }, v.Buttons.Select(b => b.Id).ToArray());
        Assert.All(v.Buttons, b => Assert.True(b.Enabled));
        Assert.Equal(Now + 5000, v.DeadlineMs);
        Assert.Null(v.NoticeKey);
    }

    [Fact]
    public void Null_session_shows_the_unassigned_flag()
    {
        Assert.True(ResponseModel.Build(Target(isNull: true), null, Inputs(name: null), Now).NameIsNull);
    }

    [Fact]
    public void Without_l2_there_are_no_allow_deny_or_option_buttons()
    {
        ResponseView perm = ResponseModel.Build(Target(), null, Inputs(l2: false), Now);
        Assert.Equal(new[] { "terminal" }, perm.Buttons.Select(b => b.Id).ToArray());
        var ask = new AskContent("s", null, "t", new[] { new AskQuestion("Which?", new[] { "A", "B" }), new AskQuestion("Then?", new[] { "C" }) });
        ResponseView q = ResponseModel.Build(Target(UnitState.Asking), null, Inputs(ask: ask, l2: false), Now);
        Assert.Equal(new[] { "answer_in_terminal" }, q.Buttons.Select(b => b.Id).ToArray());
        AskQuestion more = Assert.Single(q.MoreQuestions);
        Assert.Equal("Then?", more.Text);
    }

    [Fact]
    public void Ask_shows_the_question_with_option_buttons_then_answer_in_terminal()
    {
        var ask = new AskContent("s", null, "t", new[] { new AskQuestion("Which?", new[] { "A", "B" }) });
        ResponseView v = ResponseModel.Build(Target(UnitState.Asking), null, Inputs(ask: ask), Now);
        Assert.Equal("ask", v.Kind);
        Assert.Equal("Which?", v.Question);
        Assert.Equal(new[] { "A", "B" }, v.Options);
        Assert.Equal(new[] { "option:0", "option:1", "answer_in_terminal" }, v.Buttons.Select(b => b.Id).ToArray());
    }

    [Fact]
    public void Past_the_deadline_is_expired_with_only_the_terminal_button_enabled()
    {
        ResponseView v = ResponseModel.Build(Target(), null, Inputs(pending: Pend(Now)), Now);
        Assert.Equal(ResponseState.Expired, v.State);
        Assert.Equal("ui.response.expired", v.NoticeKey);
        Assert.Equal(new[] { "terminal" }, v.Buttons.Select(b => b.Id).ToArray());
        Assert.True(v.Buttons[0].Enabled);
    }

    [Fact]
    public void Unit_that_is_no_longer_calling_is_handled()
    {
        var done = new UnitStateView("s", "a1", 2, UnitState.Working, 0, null);
        ResponseView sub = ResponseModel.Build(Target(callAid: "a1"), "a1", Inputs(requester: done), Now);
        Assert.Equal(ResponseState.Handled, sub.State);
        Assert.Equal("ui.response.handled", sub.NoticeKey);

        MenuTarget idleMain = MenuTarget.From(Card("s", UnitState.Working) with { HostPid = 1 });
        Assert.Equal(ResponseState.Handled, ResponseModel.Build(idleMain, null, Inputs(), Now).State);
    }

    [Fact]
    public void Off_duty_session_disables_everything_including_the_terminal()
    {
        MenuTarget off = MenuTarget.From(Card("s", UnitState.OffDuty) with { HostPid = 1 });
        ResponseView v = ResponseModel.Build(off, null, Inputs(), Now);
        Assert.Equal(ResponseState.OffDuty, v.State);
        Assert.All(v.Buttons, b => Assert.False(b.Enabled));
    }

    [Fact]
    public void Terminal_button_needs_a_host_pid()
    {
        ResponseView v = ResponseModel.Build(Target(pid: null), null, Inputs(), Now);
        Assert.False(v.Buttons.Single(b => b.Id == "terminal").Enabled);
    }

    [Fact]
    public void Subagent_request_names_its_requester_by_type_or_by_number()
    {
        var typed = new UnitStateView("s", "a1", 2, UnitState.Permission, 0, null, 70_000, AgentType: "Explore");
        ResponseView t = ResponseModel.Build(Target(callAid: "a1"), "a1", Inputs(requester: typed), Now);
        Assert.Equal("Explore", t.Requester);
        Assert.Equal(0, t.StayMinutes);
        Assert.Equal(2, t.RequesterNumber);

        var untyped = typed with { AgentType = null, UnitNumber = 3 };
        ResponseView u = ResponseModel.Build(Target(callAid: "a1"), "a1", Inputs(requester: untyped), Now);
        Assert.Null(u.Requester);
        Assert.Equal(3, u.RequesterNumber);
    }
}
