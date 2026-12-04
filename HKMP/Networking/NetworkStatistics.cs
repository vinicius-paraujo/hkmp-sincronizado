using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Hkmp.Networking;

/// <summary>
/// Running totals of what one side of a connection sends and receives. The counters only observe: nothing in the
/// networking reads them to decide what to send, so counting can never change how the connection behaves.
/// Totals only grow; whoever samples them takes differences between two readings. The two exceptions are
/// <see cref="PendingResends"/> and <see cref="UnconfirmedPackets"/>, which are the current sizes of the lists that
/// hold data until the other side confirms it, so that a reading shows whether either keeps growing.
/// Byte counts are the packet bytes handed to DTLS, without its encryption overhead or the UDP and IP headers.
/// </summary>
internal sealed class NetworkStatistics {
    private long _bytesSent;
    private long _datagramsSent;
    private long _packetsSent;
    private long _fragmentedPacketsSent;
    private long _fragmentsSent;

    private long _bytesReceived;
    private long _datagramsReceived;
    private long _packetsReceived;
    private long _duplicatePackets;
    private long _latePackets;

    private long _packetsLost;
    private long _reliablePacketsLost;
    private long _lostPacketsConfirmedLate;
    private long _resentData;
    private long _resentDataDropped;

    private long _fragmentedPacketsReassembled;
    private long _fragmentedPacketsExpired;
    private long _fragmentedPacketsEvicted;

    private readonly ConcurrentDictionary<string, long> _sentBytesByKind = new();

    private Func<int> _pendingResends = () => 0;
    private Func<int> _unconfirmedPackets = () => 0;

    /// <summary>Lost packets whose reliable data is waiting for the other side to confirm it, right now.</summary>
    public long PendingResends => _pendingResends();

    /// <summary>Sent packets still waiting for an acknowledgement, right now.</summary>
    public long UnconfirmedPackets => _unconfirmedPackets();

    /// <summary>
    /// Read the sizes of the lists that wait for confirmations from their owner whenever they are asked for.
    /// </summary>
    public void WatchSizes(Func<int> pendingResends, Func<int> unconfirmedPackets) {
        _pendingResends = pendingResends;
        _unconfirmedPackets = unconfirmedPackets;
    }

    /// <summary>Bytes of the datagrams handed to DTLS, fragments included.</summary>
    public long BytesSent => Interlocked.Read(ref _bytesSent);

    /// <summary>Datagrams handed to DTLS: one per whole packet and one per fragment.</summary>
    public long DatagramsSent => Interlocked.Read(ref _datagramsSent);

    /// <summary>Update packets sent, each counted once however many fragments it took.</summary>
    public long PacketsSent => Interlocked.Read(ref _packetsSent);

    /// <summary>Update packets that were too large for one datagram.</summary>
    public long FragmentedPacketsSent => Interlocked.Read(ref _fragmentedPacketsSent);

    /// <summary>Datagrams that carried a fragment.</summary>
    public long FragmentsSent => Interlocked.Read(ref _fragmentsSent);

    /// <summary>Bytes of the datagrams that DTLS delivered, fragments included.</summary>
    public long BytesReceived => Interlocked.Read(ref _bytesReceived);

    /// <summary>Datagrams that DTLS delivered.</summary>
    public long DatagramsReceived => Interlocked.Read(ref _datagramsReceived);

    /// <summary>Update packets read, after any fragments were put back together.</summary>
    public long PacketsReceived => Interlocked.Read(ref _packetsReceived);

    /// <summary>Update packets whose sequence number had already arrived.</summary>
    public long DuplicatePackets => Interlocked.Read(ref _duplicatePackets);

    /// <summary>Update packets that arrived after a packet with a higher sequence number.</summary>
    public long LatePackets => Interlocked.Read(ref _latePackets);

    /// <summary>Sent update packets that were not confirmed within the expected round trip.</summary>
    public long PacketsLost => Interlocked.Read(ref _packetsLost);

    /// <summary>Lost update packets that carried reliable data, which is then sent again.</summary>
    public long ReliablePacketsLost => Interlocked.Read(ref _reliablePacketsLost);

    /// <summary>Packets counted as lost whose confirmation came later: they were slow, not lost.</summary>
    public long LostPacketsConfirmedLate => Interlocked.Read(ref _lostPacketsConfirmedLate);

    /// <summary>Times the reliable data of a lost packet was written into an outgoing packet again.</summary>
    public long ResentData => Interlocked.Read(ref _resentData);

    /// <summary>Received resends of data that had already arrived, which are dropped unread.</summary>
    public long ResentDataDropped => Interlocked.Read(ref _resentDataDropped);

    /// <summary>Packets that arrived as fragments and were put back together.</summary>
    public long FragmentedPacketsReassembled => Interlocked.Read(ref _fragmentedPacketsReassembled);

    /// <summary>Packets dropped because a fragment did not arrive in time.</summary>
    public long FragmentedPacketsExpired => Interlocked.Read(ref _fragmentedPacketsExpired);

    /// <summary>Incomplete packets dropped to make room while too many were waiting for fragments.</summary>
    public long FragmentedPacketsEvicted => Interlocked.Read(ref _fragmentedPacketsEvicted);

    /// <summary>
    /// Bytes sent per kind of data, keyed by the data's ID; addon data is keyed by the addon ID and the addon's own
    /// packet ID. What the keys do not cover is the packet's own framing: headers, ID flags and acknowledgements.
    /// </summary>
    public IReadOnlyDictionary<string, long> SentBytesByKind => new Dictionary<string, long>(_sentBytesByKind);

    /// <summary>
    /// One line with the totals that tell whether data is getting through: what arrived, what was lost or resent,
    /// and what is still waiting. Meant for the log when something that should have arrived did not.
    /// </summary>
    public string Summary() =>
        $"received {PacketsReceived} packets ({DuplicatePackets} duplicate, {LatePackets} late), " +
        $"lost {PacketsLost} ({ReliablePacketsLost} reliable, {LostPacketsConfirmedLate} confirmed late), " +
        $"resent {ResentData}, resends dropped as duplicate {ResentDataDropped}, " +
        $"fragmented reassembled {FragmentedPacketsReassembled}, expired {FragmentedPacketsExpired}, " +
        $"evicted {FragmentedPacketsEvicted}, pending resends {PendingResends}, unconfirmed {UnconfirmedPackets}";

    /// <summary>Counts an update packet sent, with the bytes each kind of data took in it.</summary>
    public void CountPacketSent(IReadOnlyDictionary<string, int> bytesByKind) {
        Interlocked.Increment(ref _packetsSent);
        foreach (var pair in bytesByKind) {
            _sentBytesByKind.AddOrUpdate(pair.Key, pair.Value, (_, total) => total + pair.Value);
        }
    }

    /// <summary>Counts a datagram handed to DTLS.</summary>
    public void CountDatagramSent(int bytes) {
        Interlocked.Increment(ref _datagramsSent);
        Interlocked.Add(ref _bytesSent, bytes);
    }

    /// <summary>Counts an update packet sent as the given number of fragments.</summary>
    public void CountFragmentedPacketSent(int fragments) {
        Interlocked.Increment(ref _fragmentedPacketsSent);
        Interlocked.Add(ref _fragmentsSent, fragments);
    }

    /// <summary>Counts a datagram that DTLS delivered.</summary>
    public void CountDatagramReceived(int bytes) {
        Interlocked.Increment(ref _datagramsReceived);
        Interlocked.Add(ref _bytesReceived, bytes);
    }

    /// <summary>Counts an update packet read, and whether it was a duplicate or arrived late.</summary>
    public void CountPacketReceived(bool duplicate, bool late) {
        Interlocked.Increment(ref _packetsReceived);
        if (duplicate) Interlocked.Increment(ref _duplicatePackets);
        if (late) Interlocked.Increment(ref _latePackets);
    }

    /// <summary>Counts a sent update packet as lost, and whether it carried reliable data.</summary>
    public void CountPacketLost(bool reliable) {
        Interlocked.Increment(ref _packetsLost);
        if (reliable) Interlocked.Increment(ref _reliablePacketsLost);
    }

    /// <summary>Counts the confirmation of a packet already counted as lost.</summary>
    public void CountLostPacketConfirmed() => Interlocked.Increment(ref _lostPacketsConfirmedLate);

    /// <summary>Counts the reliable data of a lost packet written into an outgoing packet again.</summary>
    public void CountResentData() => Interlocked.Increment(ref _resentData);

    /// <summary>Counts received resends that were dropped because their data had already arrived.</summary>
    public void CountResentDataDropped(int count) => Interlocked.Add(ref _resentDataDropped, count);

    /// <summary>Counts a packet put back together from its fragments.</summary>
    public void CountFragmentedPacketReassembled() => Interlocked.Increment(ref _fragmentedPacketsReassembled);

    /// <summary>Counts packets dropped because a fragment did not arrive in time.</summary>
    public void CountFragmentedPacketsExpired(int count) => Interlocked.Add(ref _fragmentedPacketsExpired, count);

    /// <summary>Counts an incomplete packet dropped to make room.</summary>
    public void CountFragmentedPacketEvicted() => Interlocked.Increment(ref _fragmentedPacketsEvicted);
}
