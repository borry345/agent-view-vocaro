using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AgentView.App;

/// <summary>Which characters have art under assets\characters. Only those can be recruited, so none shows as a placeholder.</summary>
internal static class CharacterArt
{
    /// <summary>Ids with a portrait or a rig, in the given order; null (no restriction) when there is no art at all.</summary>
    internal static IReadOnlyList<string>? Available(string assetsDir, IEnumerable<string> ids)
    {
        List<string> found = ids.Where(id => HasArt(Path.Combine(assetsDir, "characters", id, "default"))).ToList();
        return found.Count == 0 ? null : found;
    }

    private static bool HasArt(string dir) =>
        File.Exists(Path.Combine(dir, "portrait.png")) || File.Exists(Path.Combine(dir, "rig", "character.json"));
}
