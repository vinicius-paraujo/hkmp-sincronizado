using Hkmp.Networking;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client;

/// <summary>
/// Decides when to ask the server again for the description of the room the player entered. The server sends it once
/// on entry, and until it arrives the client shows no one already in the room and does not know who hosts it, which
/// looks like a working connection to the player. The first ask waits long enough for a description on its way, and
/// each next one waits twice as long, up to a limit, for as long as the player stays in the room. Each ask is logged
/// with the network's totals, to tell lost data from data never sent.
/// </summary>
internal sealed class RoomDescriptionWatch {
    private const float FirstAskSeconds = 3f;
    private const float LongestWaitSeconds = 20f;

    private float _enteredAt = -1f;
    private float _nextAskAt;
    private float _wait;

    /// <summary>The player entered a room and waits for its description.</summary>
    public void Start() {
        _enteredAt = Time.unscaledTime;
        _wait = FirstAskSeconds;
        _nextAskAt = _enteredAt + _wait;
    }

    /// <summary>The description arrived, or there is none to wait for.</summary>
    public void Stop() => _enteredAt = -1f;

    /// <summary>
    /// Whether the description should be asked for again now. Called every frame while connected.
    /// </summary>
    /// <param name="scene">The room the player is in.</param>
    /// <param name="statistics">The totals of the connection to the server.</param>
    /// <returns>True when an ask is due.</returns>
    public bool AskNow(string scene, NetworkStatistics statistics) {
        if (_enteredAt < 0f || Time.unscaledTime < _nextAskAt) {
            return false;
        }

        Logger.Warn(
            $"No description of room {scene} after {Time.unscaledTime - _enteredAt:0} s, asking again; " +
            $"network: {statistics.Summary()}"
        );

        _wait = Mathf.Min(_wait * 2f, LongestWaitSeconds);
        _nextAskAt = Time.unscaledTime + _wait;
        return true;
    }
}
