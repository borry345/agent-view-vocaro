using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Desktop;

/// <summary>What a character is doing, lowest to highest priority.</summary>
public enum Situation
{
    Rest,
    Complete,
    Working,
    Asking,
    Permission,
}

/// <summary>One character on the desktop. Key = character id, "sid:&lt;sid&gt;" for the temporary one of an unassigned session.</summary>
public sealed record ActorInput(string Key, string? CharId, Situation Situation, string? Sid, string? CallAid, int? HostPid);

/// <summary>F23: who is on the desktop, from the cards of the bar (BarScope.Everyone), so states are judged once.</summary>
public static class ActorRoster
{
    public static IReadOnlyList<ActorInput> From(IReadOnlyList<SessionCard> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var actors = new Dictionary<string, ActorInput>(StringComparer.Ordinal);
        foreach (SessionCard card in members)
        {
            Situation situation = Of(card);
            string key;
            if (card.CharId is { } charId && !card.IsNull)
            {
                key = charId;
            }
            else if (card.Sid is not null && situation >= Situation.Asking)
            {
                key = "sid:" + card.Sid;
            }
            else
            {
                continue;
            }

            if (!actors.TryGetValue(key, out ActorInput? best) || situation > best.Situation)
            {
                actors[key] = new ActorInput(key, card.IsNull ? null : card.CharId, situation,
                    card.State == UnitState.OffDuty ? null : card.Sid, card.CallAid, card.HostPid);
            }
        }

        return actors.Values.ToList();
    }

    private static Situation Of(SessionCard card) => card.State switch
    {
        UnitState.Permission => Situation.Permission,
        UnitState.Asking => Situation.Asking,
        UnitState.Working => Situation.Working,
        UnitState.OffDuty => Situation.Rest,
        _ => card.Effect is null ? Situation.Rest : Situation.Complete,
    };
}
