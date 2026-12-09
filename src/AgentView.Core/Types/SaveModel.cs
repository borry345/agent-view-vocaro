using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Typed view of save.json (R18). SaveStore keeps the original JSON tree and updates it in place.</summary>
public sealed class SaveModel
{
    /// <summary>Save format version.</summary>
    public int SaveVersion { get; set; } = 3;

    /// <summary>Baseline time (onboarding completion).</summary>
    public long FirstRunMs { get; set; }

    /// <summary>Last displayed game day (never decreases).</summary>
    public long LastGameDay { get; set; }

    /// <summary>Accumulated simulation clock.</summary>
    public long SimClockMs { get; set; }

    /// <summary>Onboarding completed.</summary>
    public bool Onboarded { get; set; }

    /// <summary>Currency.</summary>
    public SaveEconomy Economy { get; set; } = new();

    /// <summary>Roster in join order (orphans preserved).</summary>
    public List<SaveRosterMember> Roster { get; set; } = new();

    /// <summary>Favorites, most recent first.</summary>
    public List<Favorite> Favorites { get; set; } = new();

    /// <summary>Per-character gauges.</summary>
    public Dictionary<string, SaveCharacterState> Characters { get; set; } = new();

    /// <summary>Dorm grade and upgrade.</summary>
    public SaveDorm Dorm { get; set; } = new();

    /// <summary>Owned furniture.</summary>
    public List<SaveFurnitureItem> Furniture { get; set; } = new();

    /// <summary>Snack item counts.</summary>
    public Dictionary<string, long> Items { get; set; } = new();

    /// <summary>Session to character links.</summary>
    public Dictionary<string, SessionLink> SessionLinks { get; set; } = new();

    /// <summary>Sessions served by the null character.</summary>
    public List<NullSession> NullSessions { get; set; } = new();

    /// <summary>Folder key to regular character.</summary>
    public Dictionary<string, string> FolderRegulars { get; set; } = new();

    /// <summary>Unit instance id to last cheer time.</summary>
    public Dictionary<string, long> CheerCooldowns { get; set; } = new();

    /// <summary>Character to last big gift time.</summary>
    public Dictionary<string, long> LastBigGiftMs { get; set; } = new();

    /// <summary>Character to action streak windows.</summary>
    public Dictionary<string, Dictionary<string, StreakState>> Streaks { get; set; } = new();

    /// <summary>Applied ingest cursors.</summary>
    public SaveIngest Ingest { get; set; } = new();

    /// <summary>Time the hook gate closed, or null.</summary>
    public long? GateClosedAt { get; set; }

    /// <summary>User settings.</summary>
    public SaveSettings Settings { get; set; } = new();

    /// <summary>Cards the user tucked away.</summary>
    public SaveTucked Tucked { get; set; } = new();

    /// <summary>Characters on leave.</summary>
    public List<string> OnLeave { get; set; } = new();

    /// <summary>Hook state display copy.</summary>
    public SaveHookInfo Hook { get; set; } = new();
}
