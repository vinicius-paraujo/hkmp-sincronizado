namespace Hkmp.Networking.Packet.Data;

/// <summary>
/// Packet data for a client that entered a room and still has no description of it, asking the server for one again.
/// The description is sent once on entry, and without it the client sees no one already in the room and does not
/// know who hosts it.
/// </summary>
internal class RoomDescriptionRequest : IPacketData {
    /// <inheritdoc />
    public bool IsReliable => true;

    /// <inheritdoc />
    public bool DropReliableDataIfNewerExists => true;

    /// <summary>
    /// The name of the scene whose description the client is missing.
    /// </summary>
    public string SceneName { get; set; }

    /// <inheritdoc />
    public void WriteData(IPacket packet) {
        packet.Write(SceneName);
    }

    /// <inheritdoc />
    public void ReadData(IPacket packet) {
        SceneName = packet.ReadString();
    }
}
