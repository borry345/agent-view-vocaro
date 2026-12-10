using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;

namespace AgentView.App;

/// <summary>
/// Effect and notification sounds from assets\sounds\ (F13): the only place the app makes sound. A missing file or sound
/// device only means silence; the tray "효과음" switch turns everything off.
/// </summary>
internal sealed class Sounds : IDisposable
{
    private readonly string _dir;
    private readonly Func<bool> _enabled;
    private readonly Dictionary<string, MediaPlayer> _players = new(StringComparer.Ordinal);

    internal Sounds(string assetsDir, Func<bool> enabled)
    {
        _dir = Path.Combine(assetsDir, "sounds");
        _enabled = enabled;
    }

    /// <summary>How many sounds were started.</summary>
    internal int Played { get; private set; }

    internal void Pat() => Play("pat.wav");

    internal void Bonk() => Play("bonk.wav");

    internal void Received() => Play("Message Receive.mp3");

    internal void Sent() => Play("Message Sent.mp3");

    public void Dispose()
    {
        foreach (MediaPlayer player in _players.Values)
        {
            player.Close();
        }

        _players.Clear();
    }

    private void Play(string file)
    {
        string path = Path.Combine(_dir, file);
        if (!_enabled() || !File.Exists(path))
        {
            return;
        }

        // One player per file, kept alive: a collected player stops in the middle of the sound.
        if (!_players.TryGetValue(file, out MediaPlayer? player))
        {
            player = new MediaPlayer();
            player.Open(new Uri(path));
            _players[file] = player;
        }

        player.Position = TimeSpan.Zero;
        player.Play();
        Played++;
    }
}
