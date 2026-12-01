using Hkmp.Networking.Client;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Hkmp.Networking.Packet.Update;
using Xunit;

namespace Hkmp.NetworkTests;

/// <summary>
/// The statistics only observe the channel; these tests check that what they report matches what went through it.
/// </summary>
public class NetworkStatisticsTests {
    [Fact]
    public void A_repeated_sequence_counts_as_duplicate_and_an_older_one_as_late() {
        var updates = new ClientUpdateManager();

        foreach (ushort sequence in new ushort[] { 1, 3, 2, 3 }) {
            updates.OnReceivePacket<ServerUpdatePacket, ServerUpdatePacketId>(new ServerUpdatePacket { Sequence = sequence });
        }

        Assert.Equal(4, updates.Statistics.PacketsReceived);
        Assert.Equal(1, updates.Statistics.DuplicatePackets);
        Assert.Equal(1, updates.Statistics.LatePackets);
        updates.StopUpdates();
    }

    [Fact]
    public void Resent_data_is_measured_apart_from_the_data_the_packet_produced() {
        var lost = new ServerUpdatePacket { Sequence = 1 };
        lost.SetSendingPacketData(ServerUpdatePacketId.ChatMessage, new ChatMessage { Message = "older" });
        var current = new ServerUpdatePacket { Sequence = 2 };
        current.SetSendingPacketData(ServerUpdatePacketId.ChatMessage, new ChatMessage { Message = "newer message" });
        current.SetLostReliableData(lost);

        var raw = new Packet();
        current.CreatePacket(raw);

        var produced = current.WrittenSizes[nameof(ServerUpdatePacketId.ChatMessage)];
        var resent = current.WrittenSizes["resend/" + nameof(ServerUpdatePacketId.ChatMessage)];
        Assert.True(produced > resent, $"The longer message took {produced} bytes and the resent one {resent}.");
        Assert.True(produced + resent < raw.Length, "The framing of the packet must be left out of the kinds.");
    }

    [Fact]
    public void Dropped_resends_of_data_that_already_arrived_are_counted() {
        var updates = new ClientUpdateManager();
        updates.OnReceivePacket<ServerUpdatePacket, ServerUpdatePacketId>(new ServerUpdatePacket { Sequence = 1 });

        var lost = new ServerUpdatePacket { Sequence = 1 };
        lost.SetSendingPacketData(ServerUpdatePacketId.ChatMessage, new ChatMessage { Message = "arrived" });
        var current = new ServerUpdatePacket { Sequence = 2 };
        current.SetLostReliableData(lost);
        var raw = new Packet();
        current.CreatePacket(raw);
        var bytes = raw.ToArray();
        var read = new ServerUpdatePacket();
        Assert.True(read.ReadPacket(Assert.Single(PacketManager.HandleReceivedData(bytes, bytes.Length, new PacketFragments()))));

        updates.OnReceivePacket<ServerUpdatePacket, ServerUpdatePacketId>(read);

        Assert.Equal(1, updates.Statistics.ResentDataDropped);
        updates.StopUpdates();
    }
}
