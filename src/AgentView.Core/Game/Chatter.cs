using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// F10 abstract chatter between visible real characters. Timing uses the monotonic clock (no burst after the app was off);
/// the next chat is interval_sec [min, max] seconds away, uniform from the injected Random. Chatter only picks lines; it never
/// reads or changes any gauge (TA10-3). UI thread only.
/// </summary>
public sealed class Chatter
{
    private const string KindSolo = "solo";

    private readonly ChatterConfig _config;
    private readonly Random _rng;

    /// <summary>Creates chatter from chatter.json and the injected random source.</summary>
    public Chatter(ChatterConfig config, Random rng)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
    }

    /// <summary>Monotonic time of the next chat, or null before the first Tick.</summary>
    public long? NextAtMono { get; private set; }

    /// <summary>Same as the overload without a stage lookup: lines with min_stage are never picked.</summary>
    public ChatLine? Tick(long monoMs, IReadOnlyList<string> visibleChars) => Tick(monoMs, visibleChars, null);

    /// <summary>
    /// Returns a line when the scheduled time has come, else null. Participants are the distinct visible real character ids
    /// (null excluded by the caller): none = no chat, one = a solo line, two or more = two random participants and a non-solo
    /// line. A line with min_stage needs stageOf(id) &gt;= min_stage for every participant (stageOf null = such lines skipped).
    /// </summary>
    public ChatLine? Tick(long monoMs, IReadOnlyList<string> visibleChars, Func<string, int>? stageOf)
    {
        ArgumentNullException.ThrowIfNull(visibleChars);
        if (NextAtMono is not long due)
        {
            NextAtMono = monoMs + NextIntervalMs();
            return null;
        }

        if (monoMs < due)
        {
            return null;
        }

        NextAtMono = monoMs + NextIntervalMs();
        List<string> people = visibleChars.Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).ToList();
        if (people.Count == 0)
        {
            return null;
        }

        string a;
        string? b = null;
        if (people.Count == 1)
        {
            a = people[0];
        }
        else
        {
            int first = _rng.Next(people.Count);
            int second = _rng.Next(people.Count - 1);
            if (second >= first)
            {
                second++;
            }

            a = people[first];
            b = people[second];
        }

        bool solo = b is null;
        List<ChatterLine> lines = _config.Lines
            .Where(l => (l.Kind == KindSolo) == solo)
            .Where(l => l.MinStage is not int min || (stageOf is not null && stageOf(a) >= min && (b is null || stageOf(b) >= min)))
            .ToList();
        if (lines.Count == 0)
        {
            return null;
        }

        ChatterLine line = lines[_rng.Next(lines.Count)];
        string? reply = line.Reply is { Count: > 0 } replies ? replies[_rng.Next(replies.Count)] : null;
        return new ChatLine(line.Kind, line.Icon, reply, a, b);
    }

    /// <summary>Draws one interval in milliseconds, uniform over [min, max] seconds (inclusive).</summary>
    public long NextIntervalMs()
    {
        IReadOnlyList<int> range = _config.IntervalSec;
        long min = range.Count > 0 ? range[0] * 1_000L : 120_000L;
        long max = range.Count > 1 ? range[1] * 1_000L : min;
        if (max < min)
        {
            (min, max) = (max, min);
        }

        return min + _rng.NextInt64(max - min + 1);
    }
}
