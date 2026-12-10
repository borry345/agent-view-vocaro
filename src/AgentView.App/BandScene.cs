using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>One drawn body: placement (R17), skin, art position and pose.</summary>
internal sealed record SceneBody(BodyPlacement Placement, string SkinId, int X, int Y, string Pose);

/// <summary>One placed furniture image position.</summary>
internal sealed record SceneFurniture(string DefId, int X, int Y);

/// <summary>
/// The dorm room picture of one snapshot, in art pixels (pure: no WPF). Used for the onboarding preview, painted by
/// BandRenderer.
/// </summary>
internal sealed class BandScene
{
    private BandScene(int floorSlots, IReadOnlyList<SceneBody> bodies, IReadOnlyList<SceneFurniture> furniture)
    {
        FloorSlots = floorSlots;
        Bodies = bodies;
        Furniture = furniture;
    }

    /// <summary>Floor slots of the current grade.</summary>
    public int FloorSlots { get; }

    /// <summary>Art width.</summary>
    public int ArtWidth => BandMetrics.ArtWidth(FloorSlots);

    /// <summary>Bodies in draw order.</summary>
    public IReadOnlyList<SceneBody> Bodies { get; }

    /// <summary>Placed furniture.</summary>
    public IReadOnlyList<SceneFurniture> Furniture { get; }

    /// <summary>Builds the scene; bodies over the room capacity are left out.</summary>
    public static BandScene Build(BandModel model, GameData data)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(data);
        DormGrade grade = GradeOf(data, model.DormGrade);
        IReadOnlyList<BodyPlacement> placements = BodyLayout.PlaceBodies(model, grade, model.SortKey, data.Furniture.Furniture, data.Poses);
        var skins = model.Roster.ToDictionary(r => r.CharId, r => r.SkinId, StringComparer.Ordinal);
        int doorZone = BodyLayout.DoorZone(grade);

        var bodies = new List<SceneBody>();
        var perZone = new Dictionary<int, int>();
        foreach (BodyPlacement p in placements)
        {
            if (p.OverflowCount > 0)
            {
                continue;
            }

            int nth = perZone.GetValueOrDefault(p.Zone);
            perZone[p.Zone] = nth + 1;
            int x = p.Zone == doorZone
                ? BandMetrics.DoorX(grade.FloorSlots) + Math.Min(nth * 6, BandMetrics.DoorWidth - 8)
                : BandMetrics.ZoneX(p.Zone) + 4 + (nth * 8);
            int y = BandMetrics.FloorTop - BandMetrics.BodySize;
            string skin = p.CharId is not null && skins.TryGetValue(p.CharId, out string? s) ? s : data.Characters.NullCharacter.DefaultSkin;
            bodies.Add(new SceneBody(p, skin, x, y, p.PoseKey));
        }

        var furniture = new List<SceneFurniture>();
        foreach (FurnitureView f in (model.Furniture ?? Array.Empty<FurnitureView>()).OrderBy(f => f.Iid, StringComparer.Ordinal))
        {
            if (f.Placed is null)
            {
                continue;
            }

            if (f.Placed.SlotType == "floor" && f.Placed.Index >= 0 && f.Placed.Index < grade.FloorSlots)
            {
                furniture.Add(new SceneFurniture(f.DefId, BandMetrics.ZoneX(f.Placed.Index + 1), BandMetrics.FloorTop - BandMetrics.FloorFurnitureHeight));
            }
            else if (f.Placed.SlotType == "wall" && f.Placed.Index >= 0 && f.Placed.Index < grade.WallSlots)
            {
                furniture.Add(new SceneFurniture(f.DefId, BandMetrics.WallSlotX(f.Placed.Index), BandMetrics.BubbleStrip + 4));
            }
        }

        return new BandScene(grade.FloorSlots, bodies, furniture);
    }

    /// <summary>Grade row for a grade number (falls back to the first row).</summary>
    public static DormGrade GradeOf(GameData data, int grade)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Dorm.Grades.FirstOrDefault(g => g.Grade == grade) ?? data.Dorm.Grades[0];
    }
}
