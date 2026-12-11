using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Save settings section.</summary>
public sealed class SaveSettings
{
    /// <summary>Selected band sort key.</summary>
    public string SortKey { get; set; } = "favorite_affection";

    /// <summary>Saved band position or null for the default.</summary>
    public BandPosition? BandPos { get; set; }

    /// <summary>User-hidden band.</summary>
    public bool BandHidden { get; set; }

    /// <summary>Start with Windows.</summary>
    public bool Autostart { get; set; }

    /// <summary>Band position locked.</summary>
    public bool BandLocked { get; set; }

    /// <summary>Band stowed into the screen edge.</summary>
    public bool BandStowed { get; set; }

    /// <summary>One-time hints already shown.</summary>
    public List<string> HintsShown { get; set; } = new();

    /// <summary>"sessions_only" or "everyone".</summary>
    public string BarScope { get; set; } = "sessions_only";

    /// <summary>"title" or "folder".</summary>
    public string LabelSource { get; set; } = "title";

    /// <summary>Session tooltip on/off.</summary>
    public bool Tooltip { get; set; } = true;

    /// <summary>Characters roam the desktop (F23, "바탕화면에 내보내기").</summary>
    public bool ExportDesktop { get; set; }

    /// <summary>Effect and notification sounds.</summary>
    public bool Sound { get; set; } = true;

    /// <summary>Desktop character size in percent (tray "캐릭터 크기").</summary>
    public int DesktopSize { get; set; } = 100;

    /// <summary>Settings "개발자 모드": extra tools such as picking a character's motion.</summary>
    public bool DevMode { get; set; }
}
