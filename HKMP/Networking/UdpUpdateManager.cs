using System;
using Hkmp.Concurrency;
using Hkmp.Logging;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Hkmp.Networking.Packet.Update;
using Hkmp.Networking.Timing;
using Org.BouncyCastle.Tls;

namespace Hkmp.Networking;

/// <summary>
/// Class that manages sending the update packet. Has a simple congestion avoidance system to
/// avoid flooding the channel.
/// </summary>
internal abstract class UdpUpdateManager {
    /// <summary>
    /// The number of ack numbers from previous packets to store in the packet. 
    /// </summary>
    public const int AckSize = 64;
}

/// <inheritdoc />
internal abstract class UdpUpdateManager<TOutgoing, TPacketId> : UdpUpdateManager
    where TOutgoing : UpdatePacket<TPacketId>, new()
    where TPacketId : Enum {
    /// <summary>
    /// The MTU (maximum transfer unit) to use to send packets with. If the length of a packet exceeds this, we break
    /// it up into smaller packets before sending. This ensures that we control the breaking of packets in most
    /// cases and do not rely on smaller network devices for the breaking up as this could impact performance.
    /// This size is lower than the limit for DTLS packets, since there is a slight DTLS overhead for packets.
    /// </summary>
    private const int PacketMtu = 1200;

    /// <summary>
    /// The number of sequence numbers to store in the received queue to construct ack fields with and
    /// to check against resent data. Resent data keeps its original sequence number and can arrive seconds later,
    /// so this covers about 18 seconds at the highest send rate, much more than the acknowledgement field needs.
    /// </summary>
    private const int ReceiveQueueSize = 1024;

    /// <summary>
    /// The time in milliseconds before lost data that was resent is sent again without a confirmation.
    /// </summary>
    private const long ResendRetryMillis = 250;

    /// <summary>
    /// The size in bytes of lost data that one packet carries. Packets stay under the MTU this way, and at the
    /// send rate this still clears about 50 kilobytes per second.
    /// </summary>
    private const int ResendBudget = 1000;

    /// <summary>
    /// The lost packets that the other side has not confirmed yet.
    /// </summary>
    private readonly PendingResends<TOutgoing> _pendingResends = new();

    /// <summary>
    /// What this side sent and received on the channel, for measuring it.
    /// </summary>
    public NetworkStatistics Statistics { get; } = new();

    /// <summary>
    /// The UDP congestion manager instance.
    /// </summary>
    private readonly UdpCongestionManager<TOutgoing, TPacketId> _udpCongestionManager;

    /// <summary>
    /// The last sent sequence number.
    /// </summary>
    private ushort _localSequence;

    /// <summary>
    /// The ID of the next packet that is sent as fragments.
    /// </summary>
    private ushort _fragmentedPacketId;

    /// <summary>
    /// The last received sequence number.
    /// </summary>
    private ushort _remoteSequence;

    /// <summary>
    /// Whether a packet arrived on this channel yet. The first one sets the remote sequence, because the other side
    /// may go on with numbering it already had: a client that takes its session back keeps counting.
    /// </summary>
    private bool _remoteKnown;

    /// <summary>
    /// Fixed-size queue containing sequence numbers that have been received.
    /// </summary>
    private ConcurrentFixedSizeQueue<ushort> _receivedQueue;

    /// <summary>
    /// Sequence numbers of lost packets whose data already arrived as a resend. Kept apart from the received queue
    /// because acknowledging a lost packet would tell the other side that everything it carried arrived, including
    /// the data it was resending for older packets, which did not.
    /// </summary>
    private ConcurrentFixedSizeQueue<ushort> _resentQueue;

    /// <summary>
    /// Object to lock asynchronous accesses.
    /// </summary>
    protected readonly object Lock = new object();

    /// <summary>
    /// Object to lock so that only one update packet is numbered and sent at a time.
    /// </summary>
    private readonly object _sendLock = new object();

    /// <summary>
    /// The current instance of the update packet.
    /// </summary>
    protected TOutgoing CurrentUpdatePacket;

    /// <summary>
    /// Timer for keeping track of when to send an update packet.
    /// </summary>
    private readonly IUpdateTimer _sendTimer;

    /// <summary>
    /// Timer for keeping track of the connection timing out. Only the server has one: on the client, the
    /// connection's own deadlines decide when the server is gone.
    /// </summary>
    private readonly IUpdateTimer _heartBeatTimer;

    /// <summary>
    /// Timer for noticing that the other side went silent, well before the connection times out.
    /// </summary>
    private readonly IUpdateTimer _silenceTimer;

    /// <summary>
    /// Whether the silence event was raised and no packet has arrived since.
    /// </summary>
    private volatile bool _silent;

    /// <summary>
    /// The last used send rate for the send timer. Used to check whether the interval of the timers needs to be
    /// updated.
    /// </summary>
    private int _lastSendRate;

    /// <summary>
    /// Whether this update manager is actually updating and sending packets.
    /// </summary>
    private bool _isUpdating;
    
    /// <summary>
    /// The Socket instance to use to send packets.
    /// </summary>
    public DtlsTransport DtlsTransport { get; set; }

    /// <summary>
    /// The current send rate in milliseconds between sending packets.
    /// </summary>
    public int CurrentSendRate { get; set; } = UdpCongestionManager<TOutgoing, TPacketId>.HighSendRate;

    /// <summary>
    /// Moving average of round trip time (RTT) between sending and receiving a packet.
    /// </summary>
    public int AverageRtt => (int) System.Math.Round(_udpCongestionManager.AverageRtt);

    /// <summary>
    /// Event that is called when the other side stays silent for the drop deadline. Raised only by an update
    /// manager constructed to watch for drops.
    /// </summary>
    public event Action TimeoutEvent;

    /// <summary>
    /// Event that is called when no update has arrived for the silence deadline of the connection.
    /// </summary>
    public event Action SilenceEvent;

    /// <summary>
    /// Event that is called when an update arrives after <see cref="SilenceEvent"/> was raised.
    /// </summary>
    public event Action ResumeEvent;

    /// <summary>
    /// Construct the update manager with timers on the thread pool.
    /// </summary>
    protected UdpUpdateManager() : this(SystemUpdateTimerFactory.Instance, ConnectionTimeouts.Default, false) {
    }

    /// <summary>
    /// Construct the update manager with timers from the given factory.
    /// </summary>
    /// <param name="timers">Creates the send, heartbeat and silence timers.</param>
    /// <param name="timeouts">
    /// The deadlines of the connection. The drop deadline is long because players often connect through paths that
    /// stall for several seconds and then recover; the silence deadline is short enough that a stalled scene host is
    /// replaced before the room visibly freezes for the other players.
    /// </param>
    /// <param name="watchesDrop">Whether to raise <see cref="TimeoutEvent"/> at the drop deadline.</param>
    protected UdpUpdateManager(IUpdateTimerFactory timers, ConnectionTimeouts timeouts, bool watchesDrop) {
        _udpCongestionManager = new UdpCongestionManager<TOutgoing, TPacketId>(this);
        Statistics.WatchSizes(() => _pendingResends.Count, () => _udpCongestionManager.Unconfirmed);

        _receivedQueue = new ConcurrentFixedSizeQueue<ushort>(ReceiveQueueSize);
        _resentQueue = new ConcurrentFixedSizeQueue<ushort>(ReceiveQueueSize);

        CurrentUpdatePacket = new TOutgoing();

        // Construct the timers with correct intervals and register the Elapsed events
        _sendTimer = timers.Create(CurrentSendRate, true);
        _sendTimer.Elapsed += OnSendTimerElapsed;

        if (watchesDrop) {
            _heartBeatTimer = timers.Create((int) timeouts.Drop.TotalMilliseconds, false);
            _heartBeatTimer.Elapsed += OnHeartBeatTimerElapsed;
        }

        _silenceTimer = timers.Create((int) timeouts.Silence.TotalMilliseconds, false);
        _silenceTimer.Elapsed += OnSilenceTimerElapsed;
    }

    /// <summary>
    /// Start the update manager. This will start the send and heartbeat timers, which will respectively trigger
    /// sending update packets and trigger on connection timing out.
    /// </summary>
    public void StartUpdates() {
        // The client keeps this instance between connections, and a new server counts from zero. Old sequence
        // numbers here would make every acknowledgement point at packets the server never sent.
        lock (Lock) {
            _localSequence = 0;
            ForgetRemote();
            _pendingResends.Clear();
            _udpCongestionManager.Reset();
            CurrentUpdatePacket = new TOutgoing();
        }

        StartTimers();
    }

    /// <summary>
    /// Starts sending again over a new connection of the same session. The channel belongs to the session, so it
    /// goes on: what the old connection carried and nobody confirmed is resent, and the numbering continues, so the
    /// other side still recognises the data it already handled.
    /// </summary>
    public void ResumeUpdates() {
        lock (_sendLock) {
            lock (Lock) {
                _udpCongestionManager.HandOverUnconfirmed();
            }
        }

        StartTimers();
    }

    /// <summary>
    /// The server ended the session and the player entered again as new on this connection. The other side keeps
    /// nothing of the old session, so its reliable data is dropped and the remote side starts over; the local
    /// numbering goes on, as the server already follows it.
    /// </summary>
    public void ForgetSession() {
        lock (_sendLock) {
            lock (Lock) {
                ForgetRemote();
                _pendingResends.Clear();
                _udpCongestionManager.Reset();
                CurrentUpdatePacket = new TOutgoing();
            }
        }
    }

    /// <summary>
    /// Takes over the channel of the session from the connection a resumption replaced, which must be stopped. The
    /// numbering, the record of what arrived and the data waiting for confirmation come from it; what this
    /// connection exchanged so far is only the connection phase, whose slices are confirmed apart.
    /// </summary>
    /// <param name="previous">The update manager of the replaced connection.</param>
    public void AdoptChannelFrom(UdpUpdateManager<TOutgoing, TPacketId> previous) {
        lock (previous._sendLock) {
            lock (previous.Lock) {
                previous._udpCongestionManager.HandOverUnconfirmed();

                lock (_sendLock) {
                    lock (Lock) {
                        _localSequence = previous._localSequence;

                        // The client went on counting during the connection phase, so the newer remote sequence
                        // of the two is the one to acknowledge.
                        if (previous._remoteKnown
                            && (!_remoteKnown || IsSequenceGreaterThan(previous._remoteSequence, _remoteSequence))) {
                            _remoteSequence = previous._remoteSequence;
                            _remoteKnown = true;
                        }

                        _receivedQueue = Merged(previous._receivedQueue, _receivedQueue);
                        _resentQueue = Merged(previous._resentQueue, _resentQueue);
                        _pendingResends.TakeFrom(previous._pendingResends);
                        _udpCongestionManager.Reset();
                    }
                }
            }
        }
    }

    private void ForgetRemote() {
        _remoteSequence = 0;
        _remoteKnown = false;
        _receivedQueue = new ConcurrentFixedSizeQueue<ushort>(ReceiveQueueSize);
        _resentQueue = new ConcurrentFixedSizeQueue<ushort>(ReceiveQueueSize);
    }

    private static ConcurrentFixedSizeQueue<ushort> Merged(
        ConcurrentFixedSizeQueue<ushort> older,
        ConcurrentFixedSizeQueue<ushort> newer
    ) {
        var merged = new ConcurrentFixedSizeQueue<ushort>(ReceiveQueueSize);
        foreach (var sequence in older.GetCopy()) merged.Enqueue(sequence);
        foreach (var sequence in newer.GetCopy()) merged.Enqueue(sequence);
        return merged;
    }

    private void StartTimers() {
        _lastSendRate = CurrentSendRate;
        _sendTimer.Start();
        _heartBeatTimer?.Start();
        _silenceTimer.Start();

        _isUpdating = true;
    }

    /// <summary>
    /// Stop sending the periodic UDP update packets after sending the current one.
    /// </summary>
    public void StopUpdates() {
        if (!_isUpdating) {
            return;
        }

        _isUpdating = false;
        
        Logger.Debug("Stopping UDP updates, sending last packet");
        
        // Send the last packet
        CreateAndSendUpdatePacket();

        _sendTimer.Stop();
        _heartBeatTimer?.Stop();
        _silenceTimer.Stop();
        _silent = false;
    }

    /// <summary>
    /// Callback method for when a packet is received.
    /// </summary>
    /// <param name="packet">The packet.</param>
    /// <param name="delivered">Whether the packet's data reaches its handlers. A packet that does not is never
    /// confirmed, so its sender sends the reliable data in it again; it still shows that the connection is alive.
    /// </param>
    /// <typeparam name="TIncoming">The type of the packet.</typeparam>
    /// <typeparam name="TOtherPacketId">The type of the IDs of the packet's data.</typeparam>
    public void OnReceivePacket<TIncoming, TOtherPacketId>(TIncoming packet, bool delivered = true)
        where TIncoming : UpdatePacket<TOtherPacketId>
        where TOtherPacketId : Enum {
        _udpCongestionManager.OnReceivePackets<TIncoming, TOtherPacketId>(packet);

        var duplicate = _receivedQueue.GetCopy().Contains(packet.Sequence);
        Statistics.CountPacketReceived(
            duplicate,
            !duplicate && _remoteKnown && !IsSequenceGreaterThan(packet.Sequence, _remoteSequence)
        );

        if (delivered) {
            Acknowledge<TIncoming, TOtherPacketId>(packet);
        }

        // Reset the heart beat timer, as we have received a packet and the connection is alive
        _heartBeatTimer?.Stop();
        _heartBeatTimer?.Start();
        _silenceTimer.Stop();
        _silenceTimer.Start();

        if (_silent) {
            _silent = false;
            ResumeEvent?.Invoke();
        }
    }

    /// <summary>
    /// Records the packet as received, so the next acknowledgement confirms it, and drops the data in it that was
    /// already handled.
    /// </summary>
    /// <param name="packet">The packet.</param>
    /// <typeparam name="TIncoming">The type of the packet.</typeparam>
    /// <typeparam name="TOtherPacketId">The type of the IDs of the packet's data.</typeparam>
    private void Acknowledge<TIncoming, TOtherPacketId>(TIncoming packet)
        where TIncoming : UpdatePacket<TOtherPacketId>
        where TOtherPacketId : Enum {
        // Get the sequence number from the packet and add it to the receive queue
        var sequence = packet.Sequence;
        _receivedQueue.Enqueue(sequence);

        // Instruct the packet to drop all resent data that was received already
        var handled = _receivedQueue.GetCopy();
        foreach (var resentSequence in _resentQueue.GetCopy()) {
            handled.Enqueue(resentSequence);
        }

        Statistics.CountResentDataDropped(packet.DropDuplicateResendData(handled));

        // Lost data can arrive more than once, so what gets through now must count as handled too
        foreach (var resentSequence in packet.ResentSequences) {
            _resentQueue.Enqueue(resentSequence);
        }

        // Update the latest remote sequence number if applicable
        if (!_remoteKnown || IsSequenceGreaterThan(sequence, _remoteSequence)) {
            _remoteSequence = sequence;
            _remoteKnown = true;
        }
    }

    /// <summary>
    /// Create and send the current update packet.
    /// </summary>
    private void CreateAndSendUpdatePacket() {
        // The send timer can fire again before the previous send finished, on another thread. Two sends at once
        // would number two packets the same, and the second would take the first one's place in the congestion
        // manager, so the first could be lost without its reliable data ever being resent.
        lock (_sendLock) {
            SendNextUpdatePacket();
        }
    }

    private void SendNextUpdatePacket() {
        if (DtlsTransport == null) {
            return;
        }

        var packet = new Packet.Packet();
        TOutgoing updatePacket;

        lock (Lock) {
            _pendingResends.Resend(
                System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency,
                ResendRetryMillis,
                ResendBudget,
                lostPacket => {
                    var resent = CurrentUpdatePacket.SetLostReliableData(lostPacket);
                    if (resent) {
                        Statistics.CountResentData();
                    }

                    return resent;
                }
            );

            CurrentUpdatePacket.Sequence = _localSequence;
            CurrentUpdatePacket.Ack = _remoteSequence;

            // Fill the ack field according to which packets have been acknowledged
            var receivedQueue = _receivedQueue.GetCopy();

            for (ushort i = 0; i < AckSize; i++) {
                var pastSequence = (ushort) (_remoteSequence - i - 1);

                // Set the value in the array to whether we have this sequence number in our receive queue
                CurrentUpdatePacket.AckField[i] = receivedQueue.Contains(pastSequence);
            }

            try {
                CurrentUpdatePacket.CreatePacket(packet);
            } catch (Exception e) {
                Logger.Error($"An error occurred while trying to create packet:\n{e}");
                return;
            }

            // Reset the packet by creating a new instance,
            // but keep the original instance for reliability data re-sending
            updatePacket = CurrentUpdatePacket;
            CurrentUpdatePacket = new TOutgoing();
        }

        updatePacket.SentLength = packet.Length;
        Statistics.CountPacketSent(updatePacket.WrittenSizes);
        _udpCongestionManager.OnSendPacket(_localSequence, updatePacket);

        // Increase (and potentially wrap) the current local sequence number
        _localSequence++;

        // A packet over the (usual) MTU is sent as fragments that the receiver can put back together on its own
        if (packet.Length > PacketMtu) {
            var fragments = PacketFragments.Split(packet.ToArray(), _fragmentedPacketId++, PacketMtu);
            Statistics.CountFragmentedPacketSent(fragments.Count);
            // Each fragment is already the datagram to send, so it goes out without passing through a packet.
            foreach (var fragment in fragments) {
                SendDatagram(fragment);
            }

            return;
        }

        SendPacket(packet);
    }

    /// <summary>
    /// Callback method for when the send timer elapses. Will create and send a new update packet and update the
    /// timer interval in case the send rate changes.
    /// </summary>
    private void OnSendTimerElapsed() {
        CreateAndSendUpdatePacket();

        if (_lastSendRate != CurrentSendRate) {
            _sendTimer.Interval = CurrentSendRate;
            _lastSendRate = CurrentSendRate;
        }
    }

    /// <summary>
    /// Callback method for when the heart beat timer elapses. Will invoke the timeout event.
    /// </summary>
    private void OnHeartBeatTimerElapsed() {
        // The timer has surpassed the connection timeout value, so we call the timeout event
        TimeoutEvent?.Invoke();
    }

    /// <summary>
    /// Callback method for when the silence timer elapses. Will invoke the silence event once per silence.
    /// </summary>
    private void OnSilenceTimerElapsed() {
        _silent = true;
        SilenceEvent?.Invoke();
    }

    /// <summary>
    /// Check whether the first given sequence number is greater than the second given sequence number.
    /// Accounts for sequence number wrap-around, by inverse comparison if differences are larger than half
    /// of the sequence number space.
    /// </summary>
    /// <param name="sequence1">The first sequence number to compare.</param>
    /// <param name="sequence2">The second sequence number to compare.</param>
    /// <returns>True if the first sequence number is greater than the second sequence number.</returns>
    private bool IsSequenceGreaterThan(ushort sequence1, ushort sequence2) {
        return sequence1 > sequence2 && sequence1 - sequence2 <= 32768
               || sequence1 < sequence2 && sequence2 - sequence1 > 32768;
    }

    /// <summary>
    /// Keep the reliable data of a lost packet until the other side confirms it.
    /// </summary>
    /// <param name="lostPacket">The packet that was lost.</param>
    public void ResendReliableData(TOutgoing lostPacket) {
        lock (Lock) {
            _pendingResends.Add(lostPacket.Sequence, lostPacket, lostPacket.SentLength);
        }
    }

    /// <summary>
    /// Forget lost data that reached the other side, either in the given packet or as a resend inside it.
    /// </summary>
    /// <param name="packet">The packet that was confirmed.</param>
    public void OnPacketConfirmed(TOutgoing packet) {
        lock (Lock) {
            _pendingResends.Confirm(packet.Sequence);
            foreach (var sequence in packet.ResentSequences) {
                _pendingResends.Confirm(sequence);
            }
        }
    }

    /// <summary>
    /// Send the given packet over the corresponding medium.
    /// </summary>
    /// <param name="packet">The raw packet instance.</param>
    private void SendPacket(Packet.Packet packet) => SendDatagram(packet.ToArray());

    private void SendDatagram(byte[] buffer) {
        if (DtlsTransport != null) {
            Statistics.CountDatagramSent(buffer.Length);
        }
        
        DtlsTransport?.Send(buffer, 0, buffer.Length);
    }

    /// <summary>
    /// Either get or create an AddonPacketData instance for the given addon.
    /// </summary>
    /// <param name="addonId">The ID of the addon.</param>
    /// <param name="packetIdSize">The size of the packet ID size.</param>
    /// <returns>The instance of AddonPacketData already in the packet or a new one if no such instance
    /// exists</returns>
    private AddonPacketData GetOrCreateAddonPacketData(byte addonId, byte packetIdSize) {
        lock (Lock) {
            if (!CurrentUpdatePacket.TryGetSendingAddonPacketData(
                    addonId,
                    out var addonPacketData
                )) {
                addonPacketData = new AddonPacketData(packetIdSize);
                CurrentUpdatePacket.SetSendingAddonPacketData(addonId, addonPacketData);
            }

            return addonPacketData;
        }
    }

    /// <summary>
    /// Set (non-collection) addon data to be networked for the addon with the given ID.
    /// </summary>
    /// <param name="addonId">The ID of the addon.</param>
    /// <param name="packetId">The ID of the packet data.</param>
    /// <param name="packetIdSize">The size of the packet ID space.</param>
    /// <param name="packetData">The packet data to send.</param>
    public void SetAddonData(
        byte addonId,
        byte packetId,
        byte packetIdSize,
        IPacketData packetData
    ) {
        lock (Lock) {
            var addonPacketData = GetOrCreateAddonPacketData(addonId, packetIdSize);

            addonPacketData.PacketData[packetId] = packetData;
        }
    }

    /// <summary>
    /// Set addon data as a collection to be networked for the addon with the given ID.
    /// </summary>
    /// <param name="addonId">The ID of the addon.</param>
    /// <param name="packetId">The ID of the packet data.</param>
    /// <param name="packetIdSize">The size of the packet ID space.</param>
    /// <param name="packetData">The packet data to send.</param>
    /// <typeparam name="TPacketData">The type of the packet data in the collection.</typeparam>
    /// <exception cref="InvalidOperationException">Thrown if the packet data could not be added.</exception>
    public void SetAddonDataAsCollection<TPacketData>(
        byte addonId,
        byte packetId,
        byte packetIdSize,
        TPacketData packetData
    ) where TPacketData : IPacketData, new() {
        lock (Lock) {
            // Obtain the AddonPacketData object from the packet
            var addonPacketData = GetOrCreateAddonPacketData(addonId, packetIdSize);

            // Check whether there is already data associated with the given packet ID
            // If not, we create a new instance of PacketDataCollection and add it for that ID
            if (!addonPacketData.PacketData.TryGetValue(packetId, out var existingPacketData)) {
                existingPacketData = new PacketDataCollection<TPacketData>();
                addonPacketData.PacketData[packetId] = existingPacketData;
            }

            // Make sure that the existing packet data is a data collection and throw an exception if not
            if (!(existingPacketData is RawPacketDataCollection existingDataCollection)) {
                throw new InvalidOperationException("Could not add addon data with existing non-collection data");
            }

            // Based on whether the given packet data is a collection or not, we correctly add it to the
            // new or existing collection
            if (packetData is RawPacketDataCollection packetDataAsCollection) {
                existingDataCollection.DataInstances.AddRange(packetDataAsCollection.DataInstances);
            } else {
                existingDataCollection.DataInstances.Add(packetData);
            }
        }
    }
}
