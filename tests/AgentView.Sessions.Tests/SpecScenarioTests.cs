using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>SPEC F2 161 (TA2-1): roster miku and rin, sessions A, B, C in different folders; A goes off duty and C becomes miku.
/// The tracker produces Opened/Closed and a minimal glue applies them to the assigner the way Engine will (close -> fill -> open).</summary>
public sealed class SpecScenarioTests
{
    [Fact]
    public void SpecF2_161_ABC_ThenAOffDuty_CReplacedByMiku_TA2_1()
    {
        SessionTracker tracker = Tracker();
        var assigner = new Assigner(new AssignableChar[] { new("hatsune_miku", 1), new("kagamine_rin", 2) },
                                    Array.Empty<Favorite>(), new Dictionary<string, string>());
        var assignments = new List<Assignment>();

        void Apply(IReadOnlyList<SessionChange> changes)
        {
            foreach (SessionChange change in changes)
            {
                if (change.Kind == ChangeKind.Closed)
                {
                    assigner.OnClosed(change.Sid, change.Ts);
                    assignments.AddRange(assigner.FillVacancies(change.Ts));
                }
                else if (change.Kind == ChangeKind.Opened)
                {
                    string cwd = tracker.Session(change.Sid)!.Cwd!;
                    assignments.Add(assigner.OnOpened(change.Sid, cwd, change.Ts, AssignOrigin.LiveNew));
                }
            }
        }

        Apply(tracker.Live(Ev("PreToolUse", "A", T0, cwd: @"C:\work\a")));
        Apply(tracker.Live(Ev("PreToolUse", "B", T0 + Min, cwd: @"C:\work\b")));
        Apply(tracker.Live(Ev("PreToolUse", "C", T0 + 2 * Min, cwd: @"C:\work\c")));

        Assert.Equal(new string?[] { "hatsune_miku", "kagamine_rin", null }, assignments.Select(a => a.CharId));

        long offDutyAt = T0 + 30 * Min;
        Apply(tracker.Live(Ev("SessionEnd", "A", offDutyAt)));

        Assignment replaced = assignments.Last();
        Assert.Equal(new Assignment("C", "hatsune_miku", offDutyAt, 2, offDutyAt), replaced);
        Assert.False(assigner.IsReal("C", offDutyAt - 1));
        Assert.True(assigner.IsReal("C", offDutyAt));
        Assert.True(assigner.IsReal("B", T0));
        Assert.Equal(new[] { "B", "C" }, tracker.View().Select(v => v.Sid));
    }
}
