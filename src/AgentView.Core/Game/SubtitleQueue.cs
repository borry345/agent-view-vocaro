using System;
using System.Collections.Generic;
using System.Globalization;
using AgentView.Core.Types;

namespace AgentView.Core.Game;

/// <summary>
/// F11 subtitle queue: items show one at a time for display_sec (monotonic ms). At most queue_max entries wait; beyond that the
/// last entry becomes "and N more" (subtitle.more) covering every merged item, which are not shown individually.
/// </summary>
public sealed class SubtitleQueue
{
    private const string CountPlaceholder = "{count}";

    private readonly SubtitleConfig _config;
    private readonly StringTable _strings;
    private readonly List<Entry> _entries = new();
    private long? _shownAtMono;

    /// <summary>Creates the queue from chronicle.json subtitle settings and the string table (for the "more" template).</summary>
    public SubtitleQueue(SubtitleConfig config, StringTable strings)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    }

    /// <summary>Queued display texts, head first (the head is the current subtitle).</summary>
    public IReadOnlyList<string> Pending
    {
        get
        {
            var texts = new List<string>(_entries.Count);
            foreach (Entry entry in _entries)
            {
                texts.Add(entry.MoreCount > 0 ? MoreText(entry.MoreCount) : entry.Text);
            }

            return texts;
        }
    }

    /// <summary>Subtitle currently shown, or null when the queue is empty.</summary>
    public string? Current => _entries.Count == 0 ? null : Pending[0];

    /// <summary>Adds one rendered sentence; merges into the "more" entry when the queue is at queue_max.</summary>
    public void Enqueue(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int max = Math.Max(1, _config.QueueMax);
        if (_entries.Count < max)
        {
            _entries.Add(new Entry(text, 0));
            return;
        }

        Entry last = _entries[^1];
        _entries[^1] = new Entry(string.Empty, last.MoreCount > 0 ? last.MoreCount + 1 : 2);
    }

    /// <summary>Advances display: the head is dropped once it has been shown for display_sec.</summary>
    public void Tick(long monoMs)
    {
        if (_entries.Count == 0)
        {
            _shownAtMono = null;
            return;
        }

        if (_shownAtMono is not long shownAt)
        {
            _shownAtMono = monoMs;
            return;
        }

        if (monoMs - shownAt >= _config.DisplaySec * 1_000L)
        {
            _entries.RemoveAt(0);
            _shownAtMono = _entries.Count > 0 ? monoMs : null;
        }
    }

    private string MoreText(int count)
    {
        string template = _strings.Strings.TryGetValue(_config.MoreKey, out string? t) ? t : CountPlaceholder;
        return template.Replace(CountPlaceholder, count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private sealed record Entry(string Text, int MoreCount);
}
