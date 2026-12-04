using System.Collections.Generic;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Hkmp.Networking.Packet.Update;
using Xunit;

namespace Hkmp.NetworkTests;

/// <summary>
/// Data of an addon the receiver cannot read is skipped on its own, and the rest of the packet still arrives.
/// </summary>
public class AddonDataReadingTests {
    // No addon registers this id, so the receiver has no format for its data.
    private const byte UnknownAddon = 251;

    [Fact]
    public void Data_of_an_unknown_addon_does_not_take_the_rest_of_the_packet_with_it() {
        var sent = new ServerUpdatePacket();
        sent.SetSendingPacketData(ServerUpdatePacketId.ChatMessage, new ChatMessage { Message = "still here" });
        sent.SetSendingAddonPacketData(UnknownAddon, new AddonPacketData(1) {
            PacketData = new Dictionary<byte, IPacketData> { [0] = new ChatMessage { Message = "unreadable" } }
        });

        var raw = new Packet();
        sent.CreatePacket(raw);
        var bytes = raw.ToArray();
        var received = Assert.Single(PacketManager.HandleReceivedData(bytes, bytes.Length, new PacketFragments()));

        var read = new ServerUpdatePacket();
        Assert.True(read.ReadPacket(received), "The packet was dropped for the addon data in it.");
        Assert.Equal("still here", ((ChatMessage) read.GetPacketData()[ServerUpdatePacketId.ChatMessage]).Message);
        Assert.False(read.GetAddonPacketData().ContainsKey(UnknownAddon));
    }
}
