using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>One drawn body: placement (R17), art position, pose, R20 bubble, overlay line, number badge and speech line.</summary>
internal sealed record SceneBody(BodyPlacement Placement, string SkinId, int X, int Y, string Pose, string? Bubble,
                                 string? Overlay, string? Speech)
{
    /// <summary>True for a null character body (clicks are ignored, TA13-5).</summary>
    public bool IsNull => Placement.CharId is null;

    /// <summary>Unit number badge text for sub units (2..), else null.</summary>
    public string? Badge => Placement.UnitNumber > 1 ? Placement.UnitNumber.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
}

/// <summary>One placed furniture image position.</summary>
internal sealed record SceneFurniture(string DefId, int X, int Y);

/// <summary>
/// What the band shows for one snapshot, in art pixels (pure: no WPF). Built from Engine.Snapshot() and BodyLayout only;
/// no game rule is recomputed here. BandWindow paints the bitmap parts with BandRenderer and the text parts as WPF text.
/// </summary>
internal sealed class BandScene
{
    private const string NullNameKey = "null.name";

    private BandScene(int floorSlots, IReadOnlyList<SceneBody> bodies, IReadOnlyList<SceneFurniture> furniture, int overflow,
                      string? caption)
    {
        FloorSlots = floorSlots;
        Bodies = bodies;
        Furniture = furniture;
        Overflow = overflow;
        Caption = caption;
    }

    /// <summary>Floor slots of the current grade.</summary>
    public int FloorSlots { get; }

    /// <summary>Art width.</summary>
    public int ArtWidth => BandMetrics.ArtWidth(FloorSlots);

    /// <summary>Bodies in draw order.</summary>
    public IReadOnlyList<SceneBody> Bodies { get; }

    /// <summary>Placed furniture.</summary>
    public IReadOnlyList<SceneFurniture> Furniture { get; }

    /// <summary>Number of bodies cut by the capacity ("+N"), 0 = no badge.</summary>
    public int Overflow { get; }

    /// <summary>Subtitle or chatter line for the caption area, or null.</summary>
    public string? Caption { get; }

    /// <summary>Stable text form used to skip redraws when nothing changed (F17 idle CPU).</summary>
    public string Signature =>
        FloorSlots + "|" + Overflow + "|" + Caption + "|" + string.Join(";", Furniture) + "|" + string.Join(";", Bodies);

    /// <summary>
    /// Builds the scene. reaction/reactionCharId = the interaction reaction still on screen (pose and line on that character's
    /// main body). overlayOn = settings.overlay (null bodies keep the null name either way, F13).
    /// </summary>
    public static BandScene Build(BandModel model, GameData data, UiText text, bool overlayOn,
                                  Reaction? reaction, string? reactionCharId)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(text);
        DormGrade grade = GradeOf(data, model.DormGrade);
        IReadOnlyList<BodyPlacement> placements = BodyLayout.PlaceBodies(model, grade, model.SortKey, data.Furniture.Furniture, data.Poses);
        var sessions = model.Sessions.ToDictionary(s => s.Sid, StringComparer.Ordinal);
        var skins = model.Roster.ToDictionary(r => r.CharId, r => r.SkinId, StringComparer.Ordinal);
        int doorZone = BodyLayout.DoorZone(grade);

        var bodies = new List<SceneBody>();
        var perZone = new Dictionary<int, int>();
        int overflow = 0;
        foreach (BodyPlacement p in placements)
        {
            if (p.OverflowCount > 0)
            {
                overflow = p.OverflowCount;
                continue;
            }

            int nth = perZone.GetValueOrDefault(p.Zone);
            perZone[p.Zone] = nth + 1;
            int x = p.Zone == doorZone
                ? BandMetrics.DoorX(grade.FloorSlots) + Math.Min(nth * 6, BandMetrics.DoorWidth - 8)
                : BandMetrics.ZoneX(p.Zone) + 4 + (nth * 8);
            int y = BandMetrics.FloorTop - BandMetrics.BodySize;
            string skin = p.CharId is not null && skins.TryGetValue(p.CharId, out string? s) ? s : data.Characters.NullCharacter.DefaultSkin;
            string pose = p.PoseKey;
            string? speech = null;
            if (reaction is not null && p.CharId is not null && p.CharId == reactionCharId && p.Aid is null)
            {
                pose = reaction.PoseKey;
                speech = text.Get(reaction.LineKey);
            }

            string? bubble = p.State is UnitState st ? Bubbles.BubbleFor(st, data.Ui) : null;
            string? overlay = OverlayFor(p, sessions, model.RecentlyClosed, text, overlayOn);
            bodies.Add(new SceneBody(p, skin, x, y, pose, bubble, overlay, speech));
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

        string? caption = model.Subtitles is { Count: > 0 } subs ? subs[0] : model.Chat is ChatLine chat ? text.Get(chat.TextKey) : null;
        return new BandScene(grade.FloorSlots, bodies, furniture, overflow, caption);
    }

    /// <summary>Grade row for a grade number (falls back to the first row).</summary>
    public static DormGrade GradeOf(GameData data, int grade)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Dorm.Grades.FirstOrDefault(g => g.Grade == grade) ?? data.Dorm.Grades[0];
    }

    /// <summary>The topmost body under the art point (x, y), or null.</summary>
    public SceneBody? HitTest(double x, double y)
    {
        for (int i = Bodies.Count - 1; i >= 0; i--)
        {
            SceneBody b = Bodies[i];
            if (x >= b.X + 6 && x < b.X + BandMetrics.BodySize - 6 && y >= b.Y && y < b.Y + BandMetrics.BodySize)
            {
                return b;
            }
        }

        return null;
    }

    /// <summary>True when (x, y) lies on the room (wall, floor, door) rather than the transparent bubble strip.</summary>
    public bool IsRoom(double x, double y) => y >= BandMetrics.BubbleStrip && y < BandMetrics.ArtHeight && x >= 0 && x < ArtWidth;

    /// <summary>Left click on a body: talk for a real character; nothing for the null character or empty space (TA13-5).</summary>
    public static Command? LeftClickCommand(SceneBody? body) =>
        body is null || body.IsNull ? null : new Command(CommandKinds.Talk, body.Placement.CharId);

    /// <summary>Right click opens the unit menu only on a real character's body (TA13-5).</summary>
    public static bool OpensMenu(SceneBody? body) => body is not null && !body.IsNull;

    /// <summary>HUD game day text from the snapshot's displayed day (TA19: Core decides the value, the UI only shows it).</summary>
    public static string GameDayText(UiText text, BandModel model)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(model);
        return text.Format(UiKeys.HudGameDay, ("day", model.GameDay.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    // Off duty (F13): Engine keeps a closed session in RecentlyClosed for timing.off_duty_overlay_min; the character's resting
    // body shows "folder · off duty" while it is listed (most recent close wins).
    private static string? OverlayFor(BodyPlacement p, Dictionary<string, SessionView> sessions,
                                      IReadOnlyList<ClosedSessionView>? recentlyClosed, UiText text, bool overlayOn)
    {
        string? folder = null;
        UnitState? state = p.State;
        if (p.Sid is not null && sessions.TryGetValue(p.Sid, out SessionView? s))
        {
            folder = s.Cwd is null ? string.Empty : FolderKeys.FolderLabel(s.Cwd);
        }
        else if (p.CharId is not null
                 && recentlyClosed?.Where(c => c.CharId == p.CharId).OrderByDescending(c => c.ClosedAtMs).FirstOrDefault() is ClosedSessionView closed)
        {
            folder = closed.Cwd is null ? string.Empty : FolderKeys.FolderLabel(closed.Cwd);
            state = UnitState.OffDuty;
        }

        string? line = folder is not null && state is UnitState shown
            ? text.Format(UiKeys.OverlayFormat, ("folder", folder), ("state", text.Get("state." + Bubbles.StateId(shown))))
            : null;
        if (p.CharId is null)
        {
            string name = text.Get(NullNameKey);
            return overlayOn && line is not null ? text.Format(UiKeys.OverlayNullFormat, ("name", name), ("line", line)) : name;
        }

        return overlayOn ? line : null;
    }
}
