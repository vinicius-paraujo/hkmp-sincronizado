using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hkmp.Game.Client;

/// <summary>
/// Names the knights of the room by their players' usernames, which the server keeps unique.
/// </summary>
/// <remarks>
/// A client does not know its own player id, so a knight is sent by username: every client knows its own and the
/// other players'.
/// </remarks>
internal static class KnightNames {
    private static Func<string> _ownName;
    private static Dictionary<ushort, ClientPlayerData> _players;

    public static void Initialize(Func<string> ownName, Dictionary<ushort, ClientPlayerData> players) {
        _ownName = ownName;
        _players = players;
    }

    /// <summary>The username of the player whose knight this is, or null when it is not a knight.</summary>
    public static string NameOf(GameObject knight) {
        if (knight == null || _players == null) {
            return null;
        }

        if (HeroController.instance != null && knight == HeroController.instance.gameObject) {
            return OwnName();
        }

        foreach (var player in _players.Values) {
            if (player.PlayerObject == knight) {
                return player.Username;
            }
        }

        return null;
    }

    /// <summary>The knight of the player with this username in the local room, or null.</summary>
    public static GameObject KnightOf(string name) {
        if (string.IsNullOrEmpty(name) || _players == null) {
            return null;
        }

        if (name == OwnName()) {
            return HeroController.instance == null ? null : HeroController.instance.gameObject;
        }

        foreach (var player in _players.Values) {
            if (player.Username == name && player.IsInLocalScene) {
                return player.PlayerObject;
            }
        }

        return null;
    }

    private static string OwnName() {
        try {
            return _ownName?.Invoke();
        } catch (Exception) {
            // The username is undefined while disconnected.
            return null;
        }
    }
}
