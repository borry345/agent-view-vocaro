using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AgentView.Core.Text;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>
/// R17 body placement: which bodies are shown, in which priority order, in which zone and with which pose key. Pure and
/// deterministic (same input, same output). Zones: 1..FloorSlots are floor zones from the left, DoorZone(grade) is the door
/// at the right end, OverflowZone marks the single "+N" badge entry appended at the end when bodies exceed the capacity.
/// </summary>
public static class BodyLayout
{
    /// <summary>Sort key: favorites first (most recent first), then affection stage descending, then join order.</summary>
    public const string SortFavoriteAffection = "favorite_affection";

    /// <summary>Sort key: roster join order.</summary>
    public const string SortJoinOrder = "join_order";

    /// <summary>Sort key: NFC display name in Unicode code point order, ties by join order.</summary>
    public const string SortName = "name";

    /// <summary>Zone value of the "+N" overflow badge entry.</summary>
    public const int OverflowZone = 0;

    /// <summary>Furniture use value of desks (work spots).</summary>
    public const string UseWork = "work";

    /// <summary>Furniture use value of rest furniture (bed, sofa).</summary>
    public const string UseRest = "rest";

    /// <summary>poses.json states key for a body without a session.</summary>
    public const string IdleStateKey = "idle";

    /// <summary>poses.json actions key for working on the floor (no desk in the zone).</summary>
    public const string FloorWorkActionKey = "floor_work";

    /// <summary>Optional sprite pose key for resting on the floor when no rest furniture is free (falls back by poses.json).</summary>
    public const string FloorRestPoseKey = "walk";

    private const string FloorSlotType = "floor";

    private enum Spot
    {
        Work,
        Door,
        Rest,
    }

    /// <summary>Door zone number of a grade (right after the floor zones).</summary>
    public static int DoorZone(DormGrade grade)
    {
        ArgumentNullException.ThrowIfNull(grade);
        return grade.FloorSlots + 1;
    }

    /// <summary>Number of bodies the band shows for a grade (C4: body capacity, default = floor slots).</summary>
    public static int Capacity(DormGrade grade)
    {
        ArgumentNullException.ThrowIfNull(grade);
        return Math.Max(0, grade.BodyCapacity ?? grade.FloorSlots);
    }

    /// <summary>
    /// Places every body of model on the band of grade. Order (R17): (1) real main units (the favorite slot first, then
    /// sortKey order), (2) real sub units (character order, then unit number), (3) real characters without a session,
    /// (4) null main units (assignment time), (5) null sub units. Bodies past the capacity are cut from the end and one
    /// entry with OverflowCount = N is appended. furnitureDefs gives each placed furniture its use (work/rest); poses gives
    /// the state and action pose keys. Unknown sortKey falls back to favorite_affection.
    /// </summary>
    public static IReadOnlyList<BodyPlacement> PlaceBodies(BandModel model, DormGrade grade, string sortKey,
                                                           IReadOnlyList<FurnitureDef> furnitureDefs, PosesConfig poses)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(grade);
        ArgumentNullException.ThrowIfNull(furnitureDefs);
        ArgumentNullException.ThrowIfNull(poses);

        IReadOnlyList<string> charOrder = CharacterOrder(model, sortKey ?? SortFavoriteAffection);
        var members = new HashSet<string>(charOrder, StringComparer.Ordinal);
        var sessions = model.Sessions.ToDictionary(s => s.Sid, StringComparer.Ordinal);

        var realMains = new Dictionary<string, Body>(StringComparer.Ordinal);
        var realSubs = new List<Body>();
        var nullMains = new List<(Assignment A, Body B)>();
        var nullSubs = new List<(Assignment A, Body B)>();
        foreach (Assignment a in model.Assignments)
        {
            if (!sessions.TryGetValue(a.Sid, out SessionView? s))
            {
                continue;
            }

            UnitState mainState = s.DisplayState ?? s.MainState;
            bool isNull = a.CharId is null;
            if (!isNull && !members.Contains(a.CharId!))
            {
                continue;
            }

            if (mainState != UnitState.OffDuty)
            {
                var main = new Body(a.CharId, a.Sid, null, 1, mainState);
                if (isNull)
                {
                    nullMains.Add((a, main));
                }
                else if (!realMains.ContainsKey(a.CharId!))
                {
                    realMains[a.CharId!] = main;
                }
            }

            foreach (UnitStateView u in s.Units.Where(u => u.Aid is not null && u.State != UnitState.OffDuty))
            {
                var sub = new Body(a.CharId, a.Sid, u.Aid, u.UnitNumber, u.State);
                if (isNull)
                {
                    nullSubs.Add((a, sub));
                }
                else
                {
                    realSubs.Add(sub);
                }
            }
        }

        // The favorite slot: the most recent favorite's main unit while working or humming (R17, L2).
        string? topFavorite = model.FavoriteOrder.FirstOrDefault(members.Contains);
        Body? slotBody = topFavorite is not null && realMains.TryGetValue(topFavorite, out Body? fav)
                         && fav.State is UnitState.Working or UnitState.Humming
            ? fav
            : null;

        var ordered = new List<Body>();
        if (slotBody is not null)
        {
            ordered.Add(slotBody);
        }

        IReadOnlyList<string> mainOrder = slotBody is null ? charOrder : charOrder.Where(c => c != slotBody.CharId).Prepend(slotBody.CharId!).ToList();
        var rank = mainOrder.Select((c, i) => (c, i)).ToDictionary(p => p.c, p => p.i, StringComparer.Ordinal);
        ordered.AddRange(charOrder.Where(c => c != slotBody?.CharId && realMains.ContainsKey(c)).Select(c => realMains[c]));
        ordered.AddRange(realSubs.OrderBy(b => rank[b.CharId!]).ThenBy(b => b.UnitNumber).ThenBy(b => b.Sid, StringComparer.Ordinal));
        ordered.AddRange(charOrder.Where(c => !realMains.ContainsKey(c)).Select(c => new Body(c, null, null, 1, null)));
        var nullMainOrder = nullMains.OrderBy(p => p.A.AssignedAtMs).ThenBy(p => p.A.Sid, StringComparer.Ordinal).ToList();
        ordered.AddRange(nullMainOrder.Select(p => p.B));
        var nullRank = nullMainOrder.Select((p, i) => (p.A.Sid, i)).ToDictionary(p => p.Sid, p => p.i, StringComparer.Ordinal);
        ordered.AddRange(nullSubs
            .OrderBy(p => nullRank.TryGetValue(p.A.Sid, out int r) ? r : int.MaxValue)
            .ThenBy(p => p.A.AssignedAtMs)
            .ThenBy(p => p.A.Sid, StringComparer.Ordinal)
            .ThenBy(p => p.B.UnitNumber)
            .Select(p => p.B));

        int capacity = Capacity(grade);
        int overflow = Math.Max(0, ordered.Count - capacity);
        List<Body> visible = ordered.Take(capacity).ToList();

        Dictionary<int, FurnitureDef> zoneFurniture = FloorFurniture(model, grade, furnitureDefs);
        var occupied = new Dictionary<int, int>();
        var result = new List<BodyPlacement>(visible.Count + 1);
        foreach (Body body in visible)
        {
            int zone;
            string pose;
            if (ReferenceEquals(body, slotBody))
            {
                zone = 1;
                pose = WorkPose(body.State!.Value, zoneFurniture.TryGetValue(1, out FurnitureDef? d1) && d1.Use == UseWork, poses);
            }
            else
            {
                switch (SpotOf(body.State))
                {
                    case Spot.Door:
                        zone = DoorZone(grade);
                        pose = StatePose(poses, Bubbles.StateId(body.State!.Value));
                        break;
                    case Spot.Work:
                        zone = PickZone(grade, occupied, zoneFurniture, UseWork, UseRest);
                        pose = WorkPose(body.State!.Value, zoneFurniture.TryGetValue(zone, out FurnitureDef? dw) && dw.Use == UseWork, poses);
                        break;
                    default:
                        zone = PickZone(grade, occupied, zoneFurniture, UseRest, UseWork);
                        pose = RestPose(body.State, zoneFurniture.TryGetValue(zone, out FurnitureDef? dr) && dr.Use == UseRest ? dr : null, poses);
                        break;
                }
            }

            if (zone != DoorZone(grade))
            {
                occupied[zone] = occupied.GetValueOrDefault(zone) + 1;
            }

            result.Add(new BodyPlacement(body.CharId, body.Sid, body.Aid, body.UnitNumber, zone, pose, body.State, 0));
        }

        if (overflow > 0)
        {
            result.Add(new BodyPlacement(null, null, null, 0, OverflowZone, string.Empty, null, overflow));
        }

        return result;
    }

    /// <summary>Roster character ids (orphans excluded) in sortKey order, without the favorite slot rule.</summary>
    public static IReadOnlyList<string> CharacterOrder(BandModel model, string sortKey)
    {
        ArgumentNullException.ThrowIfNull(model);
        var views = (model.Characters ?? Array.Empty<CharacterView>()).ToDictionary(c => c.CharId, StringComparer.Ordinal);
        List<RosterEntry> roster = model.Roster.Where(r => !r.IsOrphan).OrderBy(r => r.JoinSeq).ToList();
        IOrderedEnumerable<RosterEntry> sorted;
        switch (sortKey)
        {
            case SortJoinOrder:
                sorted = roster.OrderBy(r => r.JoinSeq);
                break;
            case SortName:
                sorted = roster.OrderBy(r => NameKey(r, views), CodePointComparer.Instance).ThenBy(r => r.JoinSeq);
                break;
            default:
                var favRank = model.FavoriteOrder.Select((c, i) => (c, i))
                    .GroupBy(p => p.c, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.First().i, StringComparer.Ordinal);
                sorted = roster
                    .OrderBy(r => favRank.TryGetValue(r.CharId, out int fr) ? fr : int.MaxValue)
                    .ThenByDescending(r => views.TryGetValue(r.CharId, out CharacterView? v) ? v.Stage : 0)
                    .ThenBy(r => r.JoinSeq);
                break;
        }

        return sorted.Select(r => r.CharId).ToList();
    }

    private static string NameKey(RosterEntry r, Dictionary<string, CharacterView> views)
    {
        string name = views.TryGetValue(r.CharId, out CharacterView? v) ? v.DisplayName : r.DisplayName ?? r.CharId;
        return name.Normalize(NormalizationForm.FormC);
    }

    private static Spot SpotOf(UnitState? state) => state switch
    {
        UnitState.Working or UnitState.Humming => Spot.Work,
        UnitState.Asking or UnitState.Permission => Spot.Door,
        _ => Spot.Rest,
    };

    private static Dictionary<int, FurnitureDef> FloorFurniture(BandModel model, DormGrade grade, IReadOnlyList<FurnitureDef> defs)
    {
        var byId = new Dictionary<string, FurnitureDef>(StringComparer.Ordinal);
        foreach (FurnitureDef d in defs)
        {
            byId.TryAdd(d.Id, d);
        }

        var zones = new Dictionary<int, FurnitureDef>();
        foreach (FurnitureView f in (model.Furniture ?? Array.Empty<FurnitureView>()).OrderBy(f => f.Iid, StringComparer.Ordinal))
        {
            if (f.Placed is null || f.Placed.SlotType != FloorSlotType || f.Placed.Index < 0 || f.Placed.Index >= grade.FloorSlots)
            {
                continue;
            }

            if (byId.TryGetValue(f.DefId, out FurnitureDef? def))
            {
                zones.TryAdd(f.Placed.Index + 1, def);
            }
        }

        return zones;
    }

    // First free zone holding `wanted` furniture; else the first free zone not holding `avoid` furniture; else any free zone;
    // else (capacity above the floor slots) the least occupied zone.
    private static int PickZone(DormGrade grade, Dictionary<int, int> occupied, Dictionary<int, FurnitureDef> furniture,
                                string wanted, string avoid)
    {
        IEnumerable<int> zones = Enumerable.Range(1, Math.Max(1, grade.FloorSlots));
        var free = zones.Where(z => occupied.GetValueOrDefault(z) == 0).ToList();
        foreach (int z in free)
        {
            if (furniture.TryGetValue(z, out FurnitureDef? d) && d.Use == wanted)
            {
                return z;
            }
        }

        foreach (int z in free)
        {
            if (!furniture.TryGetValue(z, out FurnitureDef? d) || d.Use != avoid)
            {
                return z;
            }
        }

        if (free.Count > 0)
        {
            return free[0];
        }

        return zones.OrderBy(z => occupied.GetValueOrDefault(z)).ThenBy(z => z).First();
    }

    private static string WorkPose(UnitState state, bool atDesk, PosesConfig poses)
    {
        if (state == UnitState.Humming)
        {
            return StatePose(poses, Bubbles.StateId(state));
        }

        return atDesk ? StatePose(poses, Bubbles.StateId(state)) : ActionPose(poses, FloorWorkActionKey);
    }

    private static string RestPose(UnitState? state, FurnitureDef? restFurniture, PosesConfig poses)
    {
        if (restFurniture is null)
        {
            return FloorRestPoseKey;
        }

        if (state is UnitState s)
        {
            return StatePose(poses, Bubbles.StateId(s));
        }

        return restFurniture.Pose ?? StatePose(poses, IdleStateKey);
    }

    private static string StatePose(PosesConfig poses, string key) =>
        poses.States.TryGetValue(key, out string? pose) ? pose : key;

    private static string ActionPose(PosesConfig poses, string key) =>
        poses.Actions.TryGetValue(key, out string? pose) ? pose : key;

    private sealed record Body(string? CharId, string? Sid, string? Aid, int UnitNumber, UnitState? State);
}
