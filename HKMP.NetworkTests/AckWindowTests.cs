using System;
using System.Linq;
using System.Threading;
using Hkmp.Networking;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Networking.Packet.Update;
using Hkmp.NetworkTests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace Hkmp.NetworkTests;

/// <summary>
/// A sent packet waits for an acknowledgement only while one can still come: the other side acknowledges its latest
/// packet and the ones just before it, so a packet further behind is lost for good and is forgotten.
/// </summary>
public class AckWindowTests {
    private readonly ITestOutputHelper _output;

    public AckWindowTests(ITestOutputHelper output) {
        _output = output;
    }

    [Theory]
    [InlineData(1000, 1000 - UdpUpdateManager.AckSize, false)]
    [InlineData(1000, 1000 - UdpUpdateManager.AckSize - 1, true)]
    [InlineData(1000, 1001, false)]
    [InlineData(10, 65535, false)]
    [InlineData(10, 65535 - UdpUpdateManager.AckSize, true)]
    public void A_packet_is_beyond_the_window_only_when_it_is_more_than_the_ack_field_behind(int ack, int sequence, bool beyond) {
        Assert.Equal(beyond, UdpCongestionManager<ServerUpdatePacket, ServerUpdatePacketId>.IsBeyondAckWindow((ushort) ack, (ushort) sequence));
    }

    [Fact]
    public void Packets_left_behind_the_window_are_forgotten_across_the_wrap_and_their_reliable_data_resent() {
        var updates = new ClientUpdateManager();
        var congestion = new UdpCongestionManager<ServerUpdatePacket, ServerUpdatePacketId>(updates);
        const ushort first = 65500;
        const int count = 200;
        for (var i = 0; i < count; i++) {
            congestion.OnSendPacket(unchecked((ushort) (first + i)), new ServerUpdatePacket { Sequence = unchecked((ushort) (first + i)) });
        }

        var reliable = new ServerUpdatePacket { Sequence = unchecked((ushort) (first + count)) };
        reliable.SetSendingPacketData(ServerUpdatePacketId.ChatMessage, new ChatMessage { Message = "reliable" });
        reliable.CreatePacket(new Hkmp.Networking.Packet.Packet());
        congestion.OnSendPacket(reliable.Sequence, reliable);
        congestion.OnSendPacket(unchecked((ushort) (first + count + 100)), new ServerUpdatePacket());

        // The latest acknowledgement is past the wrap and far ahead of the oldest packets, with nothing in its field.
        var ack = unchecked((ushort) (first + count + UdpUpdateManager.AckSize + 1));
        congestion.OnReceivePackets<ClientUpdatePacket, ClientUpdatePacketId>(new ClientUpdatePacket { Ack = ack });

        // Only the packet ahead of the acknowledgement is still waiting; the reliable one went to be resent.
        Assert.Equal(1, congestion.Unconfirmed);
        Assert.Equal(1, updates.Statistics.PendingResends);
        Assert.Equal(1, updates.Statistics.ReliablePacketsLost);
        updates.StopUpdates();
    }

    [Fact]
    public void An_older_acknowledgement_arriving_late_does_not_move_the_window_back() {
        var updates = new ClientUpdateManager();
        var congestion = new UdpCongestionManager<ServerUpdatePacket, ServerUpdatePacketId>(updates);
        congestion.OnReceivePackets<ClientUpdatePacket, ClientUpdatePacketId>(new ClientUpdatePacket { Ack = 500 });
        congestion.OnSendPacket(600, new ServerUpdatePacket());

        // 600 is ahead of 500, but an acknowledgement of 100 would put it far behind if taken as the latest.
        congestion.OnReceivePackets<ClientUpdatePacket, ClientUpdatePacketId>(new ClientUpdatePacket { Ack = 100 });

        Assert.Equal(1, congestion.Unconfirmed);
        updates.StopUpdates();
    }

    [Fact]
    public void Under_steady_loss_the_waiting_lists_stay_small_and_empty_once_the_loss_ends() {
        using var server = new SessionServer();
        using var proxy = new FaultProxy(server.Port);
        using var client = new SessionClient("steady", "steady-key");
        Assert.True(client.Connect(proxy.Port)?.ConnectionResult == ServerConnectionResult.Accepted);
        client.Say("ready");
        Assert.True(server.WaitFor("ready", TimeSpan.FromSeconds(8)) != null, "The player never got its data through.");

        // A third of the datagrams is lost for twelve seconds, while reliable data keeps leaving. Well over a hundred
        // of the client's packets are lost: more than the acknowledgement field covers, so without forgetting them they pile up.
        proxy.LoseEvery = 3;
        long largestUnconfirmed = 0, largestPending = 0;
        var messages = Enumerable.Range(0, 120).Select(index => $"message {index}").ToArray();
        foreach (var message in messages) {
            client.Say(message);
            Thread.Sleep(100);
            largestUnconfirmed = System.Math.Max(largestUnconfirmed, client.Statistics.UnconfirmedPackets);
            largestPending = System.Math.Max(largestPending, client.Statistics.PendingResends);
        }

        proxy.LoseEvery = 0;
        foreach (var message in messages) {
            Assert.True(server.WaitFor(message, TimeSpan.FromSeconds(8)) != null, $"\"{message}\" never arrived.");
        }

        Thread.Sleep(2000);
        _output.WriteLine($"Lost {proxy.Lost} datagrams; at most {largestUnconfirmed} packets unconfirmed and "
                          + $"{largestPending} waiting to be resent; {client.Statistics.PacketsLost} counted lost; "
                          + $"{client.Statistics.UnconfirmedPackets} unconfirmed at the end.");

        Assert.True(client.Statistics.PacketsLost > UdpUpdateManager.AckSize, "Too little was lost to leave the window.");
        Assert.True(largestPending <= UdpUpdateManager.AckSize, $"{largestPending} lost packets were waiting at once.");
        Assert.Equal(0, client.Statistics.PendingResends);
        // The peak during the loss is not checked: besides the window, it holds whatever was sent since the last
        // acknowledgement arrived, which grows with how long the other side takes to answer. Once acknowledgements
        // flow again, only the window can remain, while every lost packet would remain if none were forgotten.
        Assert.True(client.Statistics.UnconfirmedPackets <= UdpUpdateManager.AckSize,
            $"{client.Statistics.UnconfirmedPackets} still unconfirmed.");
    }
}
