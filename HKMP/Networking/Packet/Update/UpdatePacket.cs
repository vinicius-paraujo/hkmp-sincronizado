using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Packet.Update;

/// <summary>
/// Abstract base class for the update packet.
/// </summary>
/// <typeparam name="TPacketId"></typeparam>
internal abstract class UpdatePacket<TPacketId> : BasePacket<TPacketId> where TPacketId : Enum {
    /// <summary>
    /// The sequence number of this packet.
    /// </summary>
    public ushort Sequence { get; set; }

    /// <summary>
    /// The acknowledgement number of this packet.
    /// </summary>
    public ushort Ack { get; set; }

    /// <summary>
    /// An array containing booleans that indicate whether sequence number (Ack - x) is also acknowledged
    /// for the x-th value in the array.
    /// </summary>
    public bool[] AckField { get; private set; }
    
    /// <summary>
    /// Resend packet data indexed by sequence number it originates from.
    /// </summary>
    protected readonly Dictionary<ushort, Dictionary<TPacketId, IPacketData>> ResendPacketData;
    
    /// <summary>
    /// Resend addon packet data indexed by sequence number it originates from.
    /// </summary>
    protected readonly Dictionary<ushort, Dictionary<byte, AddonPacketData>> ResendAddonPacketData;

    private readonly List<(TPacketId PacketId, IPacketData Data)> _earlierResentData = new();
    private readonly List<(byte AddonId, byte PacketId, IPacketData Data)> _earlierResentAddonData = new();

    /// <summary>
    /// Resent data whose ID this packet already carries newer data for, and that must still reach its handler
    /// once. It is older than the data of <see cref="BasePacket{TPacketId}.GetPacketData"/>, so it goes first.
    /// </summary>
    public IReadOnlyList<(TPacketId PacketId, IPacketData Data)> GetEarlierResentData() {
        if (!IsAllPacketDataCached) {
            CacheAllPacketData();
        }

        return _earlierResentData;
    }

    /// <summary>
    /// The addon counterpart of <see cref="GetEarlierResentData"/>.
    /// </summary>
    public IReadOnlyList<(byte AddonId, byte PacketId, IPacketData Data)> GetEarlierResentAddonData() {
        if (!IsAllPacketDataCached) {
            CacheAllPacketData();
        }

        return _earlierResentAddonData;
    }
    
    protected UpdatePacket() {
        AckField = new bool[UdpUpdateManager.AckSize];
        
        ResendPacketData = new Dictionary<ushort, Dictionary<TPacketId, IPacketData>>();
        ResendAddonPacketData = new Dictionary<ushort, Dictionary<byte, AddonPacketData>>();
    }
    
    /// <summary>
    /// Write header info into the given packet (sequence number, acknowledgement number and ack field).
    /// </summary>
    /// <param name="packet">The packet to write the header info into.</param>
    private void WriteHeaders(Packet packet) {
        packet.Write(Sequence);
        packet.Write(Ack);

        ulong ackFieldInt = 0;
        ulong currentFieldValue = 1;
        for (var i = 0; i < UdpUpdateManager.AckSize; i++) {
            if (AckField[i]) {
                ackFieldInt |= currentFieldValue;
            }

            currentFieldValue *= 2;
        }

        packet.Write(ackFieldInt);
    }

    /// <summary>
    /// Read header info from the given packet (sequence number, acknowledgement number and ack field).
    /// </summary>
    /// <param name="packet">The packet to read header info from.</param>
    private void ReadHeaders(Packet packet) {
        Sequence = packet.ReadUShort();
        Ack = packet.ReadUShort();

        // Initialize the AckField array
        AckField = new bool[UdpUpdateManager.AckSize];

        var ackFieldInt = packet.ReadULong();
        ulong currentFieldValue = 1;
        for (var i = 0; i < UdpUpdateManager.AckSize; i++) {
            AckField[i] = (ackFieldInt & currentFieldValue) != 0;

            currentFieldValue *= 2;
        }
    }

    /// <inheritdoc />
    public override void CreatePacket(Packet packet) {
        WriteHeaders(packet);
        
        base.CreatePacket(packet);
        
        // Put the length of the resend data as an ushort in the packet
        var resendLength = (ushort) ResendPacketData.Count;
        if (ResendPacketData.Count > ushort.MaxValue) {
            resendLength = ushort.MaxValue;

            Logger.Error("Length of resend packet data dictionary does not fit in ushort");
        }

        packet.Write(resendLength);

        // Data sent again after a loss is counted apart from what this packet produced itself
        WrittenSizePrefix = "resend/";

        // Add each entry of lost data to resend to the packet
        foreach (var seqPacketDataPair in ResendPacketData) {
            var seq = seqPacketDataPair.Key;
            var packetData = seqPacketDataPair.Value;

            // Make sure to not put more resend data in the packet than we specified
            if (resendLength-- == 0) {
                break;
            }

            // First write the sequence number it belongs to
            packet.Write(seq);

            // Then write the reliable packet data and note that this packet now contains reliable data
            WritePacketData(packet, packetData);
            ContainsReliableData = true;
        }
        
        // Put the length of the addon resend data as an ushort in the packet
        resendLength = (ushort) ResendAddonPacketData.Count;
        if (ResendAddonPacketData.Count > ushort.MaxValue) {
            resendLength = ushort.MaxValue;

            Logger.Error("Length of addon resend packet data dictionary does not fit in ushort");
        }

        packet.Write(resendLength);

        // Add each entry of lost addon data to resend to the packet
        foreach (var seqAddonDictPair in ResendAddonPacketData) {
            var seq = seqAddonDictPair.Key;
            var addonDataDict = seqAddonDictPair.Value;

            // Make sure to not put more resend data in the packet than we specified
            if (resendLength-- == 0) {
                break;
            }

            // First write the sequence number it belongs to
            packet.Write(seq);

            // Then write the reliable addon data for all addons and note that this packet
            // now contains reliable data
            WriteAddonDataDict(packet, addonDataDict);
            ContainsReliableData = true;
        }
        
        WrittenSizePrefix = "";

        packet.WriteLength();
    }

    /// <inheritdoc />
    public override bool ReadPacket(Packet packet) {
        // TODO: maybe get rid of exception catching in packet reading and rely on bool return values for all
        // packet reading methods (including Packet class)
        try {
            ReadHeaders(packet);
        } catch (Exception e) {
            Logger.Warn($"Exception while reading headers of packet:\n{e}");
            return false;
        }

        if (!base.ReadPacket(packet)) {
            return false;
        }

        try {
            // Read the length of the resend data
            var resendLength = packet.ReadUShort();

            while (resendLength-- > 0) {
                // Read the sequence number of the packet it was lost from
                var seq = packet.ReadUShort();

                // Create a new dictionary for the packet data and read the data from the packet into it
                var packetData = new Dictionary<TPacketId, IPacketData>();
                ReadPacketData(packet, packetData);

                // Input the data into the resend dictionary keyed by its sequence number
                ResendPacketData[seq] = packetData;
            }

            // Read the length of the addon resend data
            resendLength = packet.ReadUShort();

            while (resendLength-- > 0) {
                // Read the sequence number of the packet it was lost from
                var seq = packet.ReadUShort();

                // Create a new dictionary for the addon data and read the data from the packet into it
                var addonDataDict = new Dictionary<byte, AddonPacketData>();
                ReadAddonDataDict(packet, addonDataDict);

                // Input the dictionary into the resend dictionary keyed by its sequence number
                ResendAddonPacketData[seq] = addonDataDict;
            }
        } catch (Exception e) {
            Logger.Warn($"Exception while reading update packet resend data:\n{e}");
            return false;
        }

        return true;
    }
    
    /// <summary>
    /// The size of this packet when it was sent.
    /// </summary>
    public int SentLength { get; set; }

    /// <summary>
    /// The sequence numbers of the lost packets whose data this packet carried.
    /// </summary>
    public IEnumerable<ushort> ResentSequences => ResendPacketData.Keys.Union(ResendAddonPacketData.Keys);

    /// <summary>
    /// The sequence numbers of the lost packets whose data resent in this packet includes data with the given ID.
    /// </summary>
    /// <param name="packetId">The ID of the data.</param>
    /// <returns>The sequence numbers, in no particular order.</returns>
    public List<ushort> ResentSequencesWith(TPacketId packetId) =>
        ResendPacketData.Where(pair => pair.Value.ContainsKey(packetId)).Select(pair => pair.Key).ToList();

    /// <summary>
    /// Whether every piece of data in this packet, new or resent, has one of the given IDs. It looks at the data as
    /// read, without merging the resent data into the new, because that merge must wait until the resent data
    /// already handled was dropped.
    /// </summary>
    /// <param name="packetIds">The IDs allowed.</param>
    /// <returns>True if nothing else is in the packet.</returns>
    public bool CarriesOnly(ICollection<TPacketId> packetIds) =>
        AddonPacketData.Count == 0
        && ResendAddonPacketData.Count == 0
        && NormalPacketData.Keys.All(packetIds.Contains)
        && ResendPacketData.Values.All(data => data.Keys.All(packetIds.Contains));

    /// <summary>
    /// Set the reliable packet data contained in the lost packet as resend data in this one. Only what the lost
    /// packet produced itself: data it was resending has its own entry under its original sequence number.
    /// </summary>
    /// <param name="lostPacket">The update packet instance that was lost.</param>
    /// <returns>Whether the lost packet had anything left to resend.</returns>
    public bool SetLostReliableData(UpdatePacket<TPacketId> lostPacket) {
        var reliableData = CopyReliableDataDict(lostPacket.NormalPacketData, t => NormalPacketData.ContainsKey(t));
        if (reliableData.Count > 0) {
            ResendPacketData[lostPacket.Sequence] = reliableData;
        }

        // Create a new dictionary of addon data in which we store all reliable data from the lost packet
        // for all addons in the dictionary
        var toResendAddonData = new Dictionary<byte, AddonPacketData>();

        foreach (var idLostDataPair in lostPacket.AddonPacketData) {
            var addonId = idLostDataPair.Key;
            var addonPacketData = idLostDataPair.Value;

            // Construct a new AddonPacketData instance that holds the reliable data only
            var newAddonPacketData = addonPacketData.GetEmptyCopy();
            newAddonPacketData.PacketData = CopyReliableDataDict(
                addonPacketData.PacketData,
                rawPacketId =>
                    AddonPacketData.TryGetValue(addonId, out var existingAddonData)
                    && existingAddonData.PacketData.ContainsKey(rawPacketId));

            if (newAddonPacketData.PacketData.Count > 0) {
                toResendAddonData[addonId] = newAddonPacketData;
            }
        }

        if (toResendAddonData.Count > 0) {
            ResendAddonPacketData[lostPacket.Sequence] = toResendAddonData;
        }

        return reliableData.Count > 0 || toResendAddonData.Count > 0;
    }

    /// <summary>
    /// Copy all reliable data in the given dictionary of lost packet data into a new dictionary.
    /// </summary>
    /// <param name="lostPacketData">The dictionary containing all packet data from a lost packet.</param>
    /// <param name="reliabilityCheck">Function that checks whether for a given key there is newer data
    /// available. If it returns true, lost data will be dropped.</param>
    /// <typeparam name="TKey">The key parameter of the dictionaries to copy.</typeparam>
    /// <returns>A new dictionary containing only the reliable data.</returns>
    private Dictionary<TKey, IPacketData> CopyReliableDataDict<TKey>(
        Dictionary<TKey, IPacketData> lostPacketData,
        Func<TKey, bool> reliabilityCheck
    ) {
        // Create a new dictionary of packet data in which we store all reliable data
        var reliablePacketData = new Dictionary<TKey, IPacketData>();

        foreach (var keyDataPair in lostPacketData) {
            var key = keyDataPair.Key;
            var data = keyDataPair.Value;

            // Check if the packet data is supposed to be reliable
            if (!data.IsReliable) {
                continue;
            }

            // Check whether we can drop it since a newer version of that data already exists
            if (data.DropReliableDataIfNewerExists && reliabilityCheck(key)) {
                continue;
            }

            // Logger.Info($"  Resending {data.GetType()} data");
            reliablePacketData[key] = data;
        }

        return reliablePacketData;
    }

    /// <inheritdoc />
    protected override void CacheAllPacketData() {
        base.CacheAllPacketData();
        _earlierResentData.Clear();
        _earlierResentAddonData.Clear();

        // Resent data goes into the slot of its ID. When the slot is taken, a collection takes the resent instances
        // in; data that a newer version replaces is dropped; any other data was sent once and is handed over on its
        // own, because the other side confirms the lost packet together with this one.
        void AddResendData<TKey>(
            Dictionary<TKey, IPacketData> dataDict,
            Dictionary<TKey, IPacketData> cachedData,
            Action<TKey, IPacketData> keepApart
        ) {
            foreach (var packetIdDataPair in dataDict) {
                var packetId = packetIdDataPair.Key;
                var packetData = packetIdDataPair.Value;

                if (!cachedData.TryGetValue(packetId, out var existingPacketData)) {
                    cachedData[packetId] = packetData;
                } else if (existingPacketData is RawPacketDataCollection existingPacketDataCollection
                           && packetData is RawPacketDataCollection packetDataCollection) {
                    existingPacketDataCollection.DataInstances.AddRange(packetDataCollection.DataInstances);
                } else if (!packetData.DropReliableDataIfNewerExists) {
                    keepApart(packetId, packetData);
                }
            }
        }

        foreach (var resentPacketData in ResendPacketData.Values) {
            AddResendData(
                resentPacketData,
                CachedAllPacketData,
                (packetId, packetData) => _earlierResentData.Add((packetId, packetData))
            );
        }

        foreach (var resentAddonData in ResendAddonPacketData.Values) {
            foreach (var addonIdDataPair in resentAddonData) {
                var addonId = addonIdDataPair.Key;
                var addonPacketData = addonIdDataPair.Value;

                if (CachedAllAddonData.TryGetValue(addonId, out var existingAddonPacketData)) {
                    AddResendData(
                        addonPacketData.PacketData,
                        existingAddonPacketData.PacketData,
                        (packetId, packetData) => _earlierResentAddonData.Add((addonId, packetId, packetData))
                    );
                } else {
                    CachedAllAddonData[addonId] = addonPacketData;
                }
            }
        }
        
        IsAllPacketDataCached = true;
    }
    
    /// <summary>
    /// Drops resend data that is duplicate, i.e. that we already received in an earlier packet.
    /// </summary>
    /// <param name="receivedSequenceNumbers">A queue containing sequence numbers that were already
    /// received.</param>
    /// <returns>The number of resent entries that were dropped.</returns>
    public int DropDuplicateResendData(Queue<ushort> receivedSequenceNumbers) {
        var dropped = 0;
        // For each key in the resend dictionary, we check whether it is contained in the
        // queue of sequence numbers that we already received. If so, we remove it from the dictionary
        // because it is duplicate data that we already handled
        foreach (var resendSequence in new List<ushort>(ResendPacketData.Keys)) {
            if (receivedSequenceNumbers.Contains(resendSequence)) {
                // Logger.Info("Dropping resent data due to duplication");
                ResendPacketData.Remove(resendSequence);
                dropped++;
            }
        }

        // Do the same for addon data
        foreach (var resendSequence in new List<ushort>(ResendAddonPacketData.Keys)) {
            if (receivedSequenceNumbers.Contains(resendSequence)) {
                // Logger.Info("Dropping resent data due to duplication");
                ResendAddonPacketData.Remove(resendSequence);
                dropped++;
            }
        }

        return dropped;
    }
}
