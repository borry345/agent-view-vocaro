using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Desktop;

/// <summary>
/// When a notification sound is due, from one snapshot to the next. Received: a session starts calling or finishes a turn.
/// Sent: a session that was waiting for the user is working again. The first look only remembers.
/// </summary>
public sealed class SoundCues
{
    private const string CompleteKind = "complete";

    private Dictionary<string, (bool Working, bool Calling)>? _last;
    private HashSet<string> _done = new(StringComparer.Ordinal);

    public (bool Received, bool Sent) Observe(BandModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var now = model.Sessions.ToDictionary(
            s => s.Sid,
            s => (Working: s.MainState == UnitState.Working,
                  Calling: s.MainState is UnitState.Asking or UnitState.Permission
                           || s.Units.Any(u => u.State is UnitState.Asking or UnitState.Permission)),
            StringComparer.Ordinal);
        var done = (model.Effects ?? Array.Empty<SessionEffect>()).Where(e => e.Effect.Kind == CompleteKind)
            .Select(e => e.Sid + "|" + e.Effect.StartMs).ToHashSet(StringComparer.Ordinal);

        bool received = false;
        bool sent = false;
        if (_last is not null)
        {
            foreach ((string sid, (bool working, bool calling)) in now)
            {
                bool known = _last.TryGetValue(sid, out (bool Working, bool Calling) before);
                received |= calling && !(known && before.Calling);
                sent |= known && working && !calling && (!before.Working || before.Calling);
            }

            received |= done.Any(d => !_done.Contains(d));
        }

        _last = now;
        _done = done;
        return (received, sent);
    }
}
