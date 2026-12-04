using System.Collections.Generic;
using System.Linq;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Update;

namespace Hkmp.Networking.Client;

/// <summary>
/// Logs what happens to the server's description of a room on its way in. Without that description the client never
/// learns who else is in the room or who hosts it, and nothing later repairs it, so each arrival is worth a line:
/// whether it came as new data or as a resend, whether it was confirmed, whether it went to its handler, and which
/// resends the update manager marked as already received.
/// </summary>
internal sealed class RoomDescriptionTrace {
    private const ClientUpdatePacketId Id = ClientUpdatePacketId.PlayerAlreadyInScene;

    private readonly bool _new;
    private readonly List<ushort> _resentBefore;

    /// <summary>
    /// Notes what the packet carries before the update manager marks resends it considers already received.
    /// </summary>
    /// <param name="packet">The packet just read.</param>
    public RoomDescriptionTrace(ClientUpdatePacket packet) {
        _new = packet.TryGetSendingPacketData(Id, out _);
        _resentBefore = packet.ResentSequencesWith(Id);
    }

    /// <summary>Whether the packet carries a description at all.</summary>
    public bool Carried => _new || _resentBefore.Count > 0;

    /// <summary>
    /// Logs the fate of the description, once the packet went through the update manager and the client.
    /// </summary>
    /// <param name="packet">The packet.</param>
    /// <param name="delivered">Whether the packet was confirmed to the server.</param>
    /// <param name="accepted">Whether the connection was accepted when the packet arrived.</param>
    public void Report(ClientUpdatePacket packet, bool delivered, bool accepted) {
        if (!Carried) {
            return;
        }

        var marked = _resentBefore.Except(packet.ResentSequencesWith(Id)).ToList();
        var fate = accepted ? "handed to the handlers" : "ignored, the connection is not accepted yet";

        Logger.Info(
            $"Room description in packet {packet.Sequence}: new {_new}, " +
            $"resent from [{string.Join(", ", _resentBefore)}], marked as already received [{string.Join(", ", marked)}], " +
            $"confirmed {delivered}, {fate}"
        );
    }
}
