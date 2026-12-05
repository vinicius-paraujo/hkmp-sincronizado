using System;
using System.Collections.Generic;
using Hkmp.Api.Eventing.ServerEvents;
using Hkmp.Game.Settings;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Api.Server;

/// <summary>
/// The server manager that handles server state.
/// </summary>
public interface IServerManager {
    /// <summary>
    /// A read-only collection of all connected players.
    /// </summary>
    IReadOnlyCollection<IServerPlayer> Players { get; }

    /// <summary>
    /// A read-only <see cref="ServerSettings"/> that contains the settings related to gameplay.
    /// </summary>
    IServerSettings ServerSettings { get; }

    /// <summary>
    /// Get a specific player by their ID.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <returns>The player with the given ID, or null if no such player exists.</returns>
    IServerPlayer GetPlayer(ushort id);

    /// <summary>
    /// Try to get a specific player by their ID.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="player">The parameter that will contain the player if it exists.</param>
    /// <returns>True if the player was found, false otherwise.</returns>
    bool TryGetPlayer(ushort id, out IServerPlayer player);

    /// <summary>
    /// Send a message to the player with the given ID.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="message">The message as a string with length &lt; 256.</param>
    /// <exception cref="ArgumentException">Thrown if a player with the given ID could not be found,
    /// the message is null, the length of the message is greater than 255 or the message contains
    /// invalid characters.</exception>
    void SendMessage(ushort id, string message);

    /// <summary>
    /// Send a message to the given player.
    /// </summary>
    /// <param name="player">The player to send to.</param>
    /// <param name="message">The message as a string with length &lt; 256.</param>
    /// <exception cref="ArgumentException">Thrown if the given player is null, the message is null, the length
    /// of the message is greater than 255 or the message contains invalid characters.</exception>
    void SendMessage(IServerPlayer player, string message);

    /// <summary>
    /// Broadcast a message to all connected players.
    /// </summary>
    /// <param name="message">The message as a string with length &lt; 256.</param>
    /// <exception cref="ArgumentException">Thrown if the message is null or the length of the message is
    /// greater than 255 or the message contains invalid characters.</exception>
    void BroadcastMessage(string message);

    /// <summary>
    /// Disconnect the player with the given ID for the given reason.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="reason">The reason for the disconnect.</param>
    void DisconnectPlayer(ushort id, DisconnectReason reason);

    /// <summary>
    /// Forget the stored state of every semi-persistent room object, such as most enemies, as resting at a bench
    /// does in a single-player game. Players that enter those rooms afterwards find the objects in their initial
    /// state, unless a player changes them again.
    /// </summary>
    void ResetSemiPersistentItems();

    /// <summary>
    /// Apply the given <see cref="ServerSettings"/> to the game. Will copy all property values to the used
    /// <see cref="ServerSettings"/> instance and network the changes to all players.
    /// </summary>
    /// <param name="serverSettings">The <see cref="ServerSettings"/> to apply.</param>
    void ApplyServerSettings(ServerSettings serverSettings);

    /// <summary>
    /// Let a player host rooms or keep it from doing so. A player kept from it hosts a room only when every other
    /// player in it is also kept from it or has stopped answering; one that hosts its room when kept from it hands
    /// the room to such a player at once. Use it for a player whose body the room's enemies cannot act on, such as
    /// one that only watches. Every player may host rooms until an addon says otherwise, and a player that
    /// disconnects is forgotten. Call it from the server's own thread, as for every other method here.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="mayHost">Whether the player may host rooms.</param>
    void SetMayHostScenes(ushort id, bool mayHost);

    /// <summary>
    /// Whether the room object with the given name was recorded as taken for every player, such as an item picked
    /// up in a past session. Only objects whose state the server keeps for every player are recorded; for any other
    /// object this is false. Call it from the server's own thread.
    /// </summary>
    /// <param name="id">The name of the object in its room.</param>
    /// <param name="sceneName">The name of the room.</param>
    bool IsSharedItemTaken(string id, string sceneName);

    /// <summary>
    /// Record the room object with the given name as taken for every player, and send that to every other player,
    /// as if the taker had reported it. The taker is left out because its own game records the change as it applies
    /// the pickup; receiving it first would make its game treat the object as taken by someone else. Returns false,
    /// and changes nothing, for an object whose state the server does not keep for every player. Call it from the
    /// server's own thread.
    /// </summary>
    /// <param name="id">The name of the object in its room.</param>
    /// <param name="sceneName">The name of the room.</param>
    /// <param name="takerId">The ID of the player who takes the object.</param>
    bool TakeSharedItem(string id, string sceneName, ushort takerId);

    /// <summary>
    /// Read a player data integer that only the server decides, as stored for the whole world. Returns false when the
    /// value is not one the server decides, or when no value was stored yet. Call it from the server's own thread.
    /// </summary>
    /// <param name="name">The name of the player data field.</param>
    /// <param name="value">The stored value.</param>
    bool TryGetSharedInt(string name, out int value);

    /// <summary>
    /// Store a player data integer that only the server decides, so it is saved and handed to joining players. It is
    /// not sent to connected players: the caller tells them, in step with whatever else the change means. Returns
    /// false, and changes nothing, for a value the server does not decide. Call it from the server's own thread.
    /// </summary>
    /// <param name="name">The name of the player data field.</param>
    /// <param name="value">The new value.</param>
    bool SetSharedInt(string name, int value);

    /// <summary>
    /// Event that is called when a player connects to the server.
    /// </summary>
    event Action<IServerPlayer> PlayerConnectEvent;

    /// <summary>
    /// Event that is called when a player disconnects from the server.
    /// </summary>
    event Action<IServerPlayer> PlayerDisconnectEvent;

    /// <summary>
    /// Event that is called when a player enters a scene.
    /// </summary>
    event Action<IServerPlayer> PlayerEnterSceneEvent;

    /// <summary>
    /// Event that is called when a players leaves a scene.
    /// </summary>
    event Action<IServerPlayer> PlayerLeaveSceneEvent;

    /// <summary>
    /// Event that is called when a player sends a chat message.
    /// </summary>
    event Action<IPlayerChatEvent> PlayerChatEvent;

    /// <summary>
    /// Event that is called when the server records the death of an entity in a room.
    /// </summary>
    event Action<IEntityDeathEvent> EntityDeathEvent;
}
