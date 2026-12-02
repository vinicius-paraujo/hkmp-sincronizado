using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Update;

namespace Hkmp.Networking;

/// <summary>
/// UDP congestion manager to avoid flooding the network channel.
/// </summary>
/// <typeparam name="TOutgoing">The type of the outgoing packet.</typeparam>
/// <typeparam name="TPacketId">The type of the packet ID.</typeparam>
internal class UdpCongestionManager<TOutgoing, TPacketId>
    where TOutgoing : UpdatePacket<TPacketId>, new()
    where TPacketId : Enum {
    /// <summary>
    /// Number of milliseconds between sending packets if the channel is clear.
    /// </summary>
    public const int HighSendRate = 17;

    /// <summary>
    /// Number of milliseconds between sending packet if the channel is congested.
    /// </summary>
    private const int LowSendRate = 50;

    /// <summary>
    /// The round trip time threshold after which we switch to the low send rate.
    /// </summary>
    private const int CongestionThreshold = 500;

    /// <summary>
    /// The maximum time threshold (in milliseconds) in which we need to have a good RTT before switching
    /// send rates.
    /// </summary>
    private const int MaximumSwitchThreshold = 60000;

    /// <summary>
    /// The minimum time threshold (in milliseconds) in which we need to have a good RTT before switching
    /// send rates.
    /// </summary>
    private const int MinimumSwitchThreshold = 1000;

    /// <summary>
    /// If we switch from High to Low send rates, without even spending this amount of time, we increase
    /// the switch threshold.
    /// </summary>
    private const int TimeSpentCongestionThreshold = 10000;

    /// <summary>
    /// The maximum expected round-trip time during connection. This is to ensure that we do not mark
    /// packets as lost while we are still connecting.
    /// </summary>
    private const int MaximumExpectedRttDuringConnection = 5000;

    /// <summary>
    /// The corresponding update manager from which we receive the packets that we calculate the RTT from.
    /// </summary>
    private readonly UdpUpdateManager<TOutgoing, TPacketId> _udpUpdateManager;

    /// <summary>
    /// Dictionary containing for each sequence number the corresponding packet and stopwatch. We use this
    /// to check the RTT of sent packets and to resend packets that contain reliable data if they time out.
    /// </summary>
    private readonly ConcurrentDictionary<ushort, SentPacket<TOutgoing, TPacketId>> _sentQueue;

    /// <summary>
    /// The highest sequence number the other side acknowledged as its latest, or -1 before any acknowledgement.
    /// </summary>
    private int _newestAck = -1;

    /// <summary>
    /// The sent packets that are still waiting for an acknowledgement.
    /// </summary>
    public int Unconfirmed => _sentQueue.Count;

    /// <summary>
    /// Whether we have received our first packet from the server.
    /// </summary>
    private bool _firstPacketReceived;

    /// <summary>
    /// The current average round trip time.
    /// </summary>
    public float AverageRtt { get; private set; }

    /// <summary>
    /// The maximum expected round trip time of a packet after which it is considered lost.
    /// </summary>
    private int MaximumExpectedRtt {
        get {
            // If we haven't received the first packet yet, we use a high value as the expected RTT
            // to ensure connection is established
            if (!_firstPacketReceived) {
                return MaximumExpectedRttDuringConnection;
            }

            // Average round-trip time times 2, with a max of 1000 and a min of 200
            return System.Math.Min(
                1000,
                System.Math.Max(
                    200,
                    (int) System.Math.Ceiling(AverageRtt * 2)
                )
            );
        }
    }

    /// <summary>
    /// Whether the channel is currently congested.
    /// </summary>
    private bool _isChannelCongested;

    /// <summary>
    /// The current time for which we need to have a good RTT before switching send rates.
    /// </summary>
    private int _currentSwitchTimeThreshold;

    /// <summary>
    /// Whether we have spent the threshold in a high send rate. If so, we don't increase the
    /// switchTimeThreshold if we switch again.
    /// </summary>
    private bool _spentTimeThreshold;

    /// <summary>
    /// The stopwatch keeping track of time spent below the threshold with the average RTT.
    /// </summary>
    private readonly Stopwatch _belowThresholdStopwatch;

    /// <summary>
    /// The stopwatch keeping track of time spent in either congested or non-congested mode.
    /// </summary>
    private readonly Stopwatch _currentCongestionStopwatch;

    /// <summary>
    /// Construct the congestion manager with the given update manager.
    /// </summary>
    /// <param name="udpUpdateManager">The UDP update manager.</param>
    public UdpCongestionManager(UdpUpdateManager<TOutgoing, TPacketId> udpUpdateManager) {
        _udpUpdateManager = udpUpdateManager;

        _sentQueue = new ConcurrentDictionary<ushort, SentPacket<TOutgoing, TPacketId>>();

        AverageRtt = 0f;
        _currentSwitchTimeThreshold = 10000;

        _belowThresholdStopwatch = new Stopwatch();
        _currentCongestionStopwatch = new Stopwatch();
    }

    /// <summary>
    /// Callback method for when we receive a packet.
    /// </summary>
    /// <param name="packet">The incoming packet.</param>
    /// <typeparam name="TIncoming">The type of the incoming packet.</typeparam>
    /// <typeparam name="TOtherPacketId">The type of the outgoing packet ID.</typeparam>
    public void OnReceivePackets<TIncoming, TOtherPacketId>(TIncoming packet)
        where TIncoming : UpdatePacket<TOtherPacketId>
        where TOtherPacketId : Enum {
        if (!_firstPacketReceived) {
            _firstPacketReceived = true;
        }

        // Check the congestion of the latest ack
        CheckCongestion(packet.Ack);

        // Check the congestion of all acknowledged packet in the ack field
        for (ushort i = 0; i < UdpUpdateManager.AckSize; i++) {
            if (packet.AckField[i]) {
                var sequenceToCheck = (ushort) (packet.Ack - i - 1);

                CheckCongestion(sequenceToCheck);
            }
        }

        ForgetUnconfirmable(packet.Ack);
    }

    /// <summary>
    /// Forget the sent packets that no acknowledgement can confirm anymore. The other side acknowledges its latest
    /// packet and the <see cref="UdpUpdateManager.AckSize"/> before it, so once it acknowledges a packet further
    /// ahead, an older one that was not confirmed is lost for good. Its reliable data is handed over to be resent
    /// first, if that did not happen yet, so forgetting it loses nothing. Without this, a lost packet would stay
    /// until its sequence number came round again, tens of minutes later, and every send would walk past it.
    /// </summary>
    /// <param name="ack">The latest sequence number the other side acknowledged in the packet just received.</param>
    private void ForgetUnconfirmable(ushort ack) {
        // Packets can arrive out of order, so an older acknowledgement must not move the window back
        if (_newestAck >= 0 && !IsAfter(ack, (ushort) _newestAck)) {
            return;
        }

        _newestAck = ack;

        foreach (var pair in _sentQueue) {
            if (!IsBeyondAckWindow(ack, pair.Key)) {
                continue;
            }

            MarkLost(pair.Value);
            _sentQueue.TryRemove(pair.Key, out _);
        }
    }

    /// <summary>
    /// Whether the sequence number is too far behind the latest acknowledgement to ever be acknowledged.
    /// </summary>
    /// <param name="ack">The latest acknowledged sequence number.</param>
    /// <param name="sequence">The sequence number of a sent packet.</param>
    internal static bool IsBeyondAckWindow(ushort ack, ushort sequence) {
        var behind = (ushort) (ack - sequence);
        // More than half the sequence space behind means the packet is ahead of the acknowledgement instead
        return behind > UdpUpdateManager.AckSize && behind <= 32768;
    }

    /// <summary>
    /// Whether the first sequence number comes after the second, allowing for the numbers wrapping around.
    /// </summary>
    private static bool IsAfter(ushort sequence1, ushort sequence2) {
        var ahead = (ushort) (sequence1 - sequence2);
        return ahead != 0 && ahead <= 32768;
    }

    /// <summary>
    /// Count the packet as lost and hand its reliable data over to be resent, unless that was already done.
    /// </summary>
    private void MarkLost(SentPacket<TOutgoing, TPacketId> sentPacket) {
        if (sentPacket.Lost) {
            return;
        }

        sentPacket.Lost = true;
        _udpUpdateManager.Statistics.CountPacketLost(sentPacket.Packet.ContainsReliableData);

        if (sentPacket.Packet.ContainsReliableData) {
            _udpUpdateManager.ResendReliableData(sentPacket.Packet);
        }
    }

    /// <summary>
    /// The connection that carried the sent packets is gone: the reliable data of each packet not confirmed yet goes
    /// to be resent on the next connection, and the packets are forgotten, since no acknowledgement for them can come
    /// through the new one in time to measure anything.
    /// </summary>
    public void HandOverUnconfirmed() {
        foreach (var sentPacket in _sentQueue.Values) {
            if (!sentPacket.Lost && sentPacket.Packet.ContainsReliableData) {
                sentPacket.Lost = true;
                _udpUpdateManager.ResendReliableData(sentPacket.Packet);
            }
        }

        _sentQueue.Clear();
        _newestAck = -1;
    }

    /// <summary>
    /// Forget the sent packets without handing their reliable data over, for a channel whose data is dropped or was
    /// handed over already, and wait again for the first packet from the other side.
    /// </summary>
    public void Reset() {
        _sentQueue.Clear();
        _newestAck = -1;
        _firstPacketReceived = false;
    }

    /// <summary>
    /// Check the congestion after receiving the given sequence number that was acknowledged. We also
    /// switch send rates in this method if the average RTT is consistently high/low.
    /// </summary>
    /// <param name="sequence">The acknowledged sequence number.</param>
    private void CheckCongestion(ushort sequence) {
        if (!_sentQueue.TryGetValue(sequence, out var sentPacket)) {
            return;
        }

        _sentQueue.TryRemove(sequence, out _);
        _udpUpdateManager.OnPacketConfirmed(sentPacket.Packet);
        if (sentPacket.Lost) {
            _udpUpdateManager.Statistics.CountLostPacketConfirmed();
        }

        var stopwatch = sentPacket.Stopwatch;

        var rtt = stopwatch.ElapsedMilliseconds;

        // If the average RTT is not set yet (highly unlikely that is zero), we set the average directly
        // rather than calculate a moving (inaccurate) average
        if (AverageRtt == 0) {
            AverageRtt = rtt;
            return;
        }

        var difference = rtt - AverageRtt;

        // Adjust average with 1/10th of difference
        AverageRtt += difference * 0.1f;

        if (_isChannelCongested) {
            // If the stopwatch for checking packets below the threshold was already running
            if (_belowThresholdStopwatch.IsRunning) {
                // If our average is above the threshold again, we reset the stopwatch
                if (AverageRtt > CongestionThreshold) {
                    _belowThresholdStopwatch.Reset();
                }
            } else {
                // If the stopwatch wasn't running, and we are below the threshold
                // we can start the stopwatch again
                if (AverageRtt < CongestionThreshold) {
                    _belowThresholdStopwatch.Start();
                }
            }

            // If the average RTT was below the threshold for a certain amount of time,
            // we can go back to high send rates
            if (_belowThresholdStopwatch.IsRunning
                && _belowThresholdStopwatch.ElapsedMilliseconds > _currentSwitchTimeThreshold) {
                Logger.Debug("Switched to non-congested send rates");

                _isChannelCongested = false;

                _udpUpdateManager.CurrentSendRate = HighSendRate;

                // Reset whether we have spent the threshold in non-congested mode
                _spentTimeThreshold = false;

                // Since we switched send rates, we restart the stopwatch again
                _currentCongestionStopwatch.Reset();
                _currentCongestionStopwatch.Start();
            }
        } else {
            // If the channel is not congested, we check whether we have spent a certain
            // amount of time in this mode, and decrease the switch threshold
            if (_currentCongestionStopwatch.ElapsedMilliseconds > TimeSpentCongestionThreshold) {
                // We spent at least the threshold in non-congestion mode
                _spentTimeThreshold = true;

                _currentCongestionStopwatch.Reset();
                _currentCongestionStopwatch.Start();

                // Also cap it at a minimum
                _currentSwitchTimeThreshold =
                    System.Math.Max(_currentSwitchTimeThreshold / 2, MinimumSwitchThreshold);

                Logger.Debug(
                    $"Proper time spent in non-congested mode, halved switch threshold to: {_currentSwitchTimeThreshold}");

                // After we reach the minimum threshold, there's no reason to keep the stopwatch going
                if (_currentSwitchTimeThreshold == MinimumSwitchThreshold) {
                    _currentCongestionStopwatch.Reset();
                }
            }

            // If the channel was not previously congested, but our average round trip time
            // exceeds the threshold, we switch to congestion values
            if (AverageRtt > CongestionThreshold) {
                Logger.Debug("Switched to congested send rates");

                _isChannelCongested = true;

                _udpUpdateManager.CurrentSendRate = LowSendRate;

                // If we were a few seconds in the High send rates before switching again, we
                // double the threshold for switching
                if (!_spentTimeThreshold) {
                    // Also cap it at a maximum
                    _currentSwitchTimeThreshold =
                        System.Math.Min(_currentSwitchTimeThreshold * 2, MaximumSwitchThreshold);

                    Logger.Debug(
                        $"Too little time spent in non-congested mode, doubled switch threshold to: {_currentSwitchTimeThreshold}");
                }

                // Since we switched send rates, we restart the stopwatch again
                _currentCongestionStopwatch.Reset();
                _currentCongestionStopwatch.Start();
            }
        }
    }

    /// <summary>
    /// Callback method for when we send an update packet with the given sequence number.
    /// </summary>
    /// <param name="sequence">The sequence number of the sent packet.</param>
    /// <param name="updatePacket">The update packet.</param>
    public void OnSendPacket(ushort sequence, TOutgoing updatePacket) {
        // Before we add another item to our queue, we check whether some
        // already exceed the maximum expected RTT
        foreach (var seqSentPacketPair in _sentQueue) {
            var sentPacket = seqSentPacketPair.Value;

            // If the packet was not marked as lost already and the stopwatch has elapsed the maximum expected
            // round trip time, we resend the reliable data
            if (sentPacket.Stopwatch.ElapsedMilliseconds > MaximumExpectedRtt) {
                MarkLost(sentPacket);
            }
        }

        // Now we add our new sequence number into the queue with a running stopwatch
        _sentQueue[sequence] = new SentPacket<TOutgoing, TPacketId> {
            Packet = updatePacket,
            Stopwatch = Stopwatch.StartNew()
        };
    }
}

/// <summary>
/// Data class for a packet that was sent.
/// </summary>
/// <typeparam name="TPacket">The type of the sent packet.</typeparam>
/// <typeparam name="TPacketId">The type of the packet ID for the sent packet.</typeparam>
internal class SentPacket<TPacket, TPacketId>
    where TPacket : UpdatePacket<TPacketId>
    where TPacketId : Enum {
    /// <summary>
    /// The packet that was sent.
    /// </summary>
    public TPacket Packet { get; set; }

    /// <summary>
    /// The stopwatch keeping track of the time it takes for the packet to get acknowledged.
    /// </summary>
    public Stopwatch Stopwatch { get; set; }

    /// <summary>
    /// Whether the sent packet was marked as lost because it took too long to get an acknowledgement.
    /// </summary>
    public bool Lost { get; set; }
}
