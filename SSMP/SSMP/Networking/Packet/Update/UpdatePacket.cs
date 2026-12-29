using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Logging;
using SSMP.Networking.Packet.Data;

namespace SSMP.Networking.Packet.Update;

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
    public bool[] AckField { get; private set; } = new bool[ConnectionManager.AckSize];

    /// <summary>
    /// Resend packet data indexed by sequence number it originates from.
    /// </summary>
    private readonly Dictionary<ushort, Dictionary<TPacketId, IPacketData>> _resendPacketData = new();

    /// <summary>
    /// Resend addon packet data indexed by sequence number it originates from.
    /// </summary>
    private readonly Dictionary<ushort, Dictionary<byte, AddonPacketData>> _resendAddonPacketData = new();

    /// <summary>
    /// (0.3.49) Which of the resend data is only carried along (<see cref="Carry"/>), not known to be lost.
    /// </summary>
    private readonly HashSet<ushort> _carried = [];

    /// <summary>
    /// (0.3.49) The length of this packet's own data as sent, and whether any of it is reliable.
    /// </summary>
    public int OwnLength { get; private set; }
    public bool ContainsOwnReliableData { get; private set; }

    /// <summary>
    /// Write header info into the given packet (sequence number, acknowledgement number and ack field).
    /// </summary>
    /// <param name="packet">The packet to write the header info into.</param>
    private void WriteHeaders(Packet packet) {
        packet.Write(Sequence);
        packet.Write(Ack);

        ulong ackFieldInt = 0;
        ulong currentFieldValue = 1;
        for (var i = 0; i < ConnectionManager.AckSize; i++) {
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

        // Reuse the AckField array if it's already allocated with the correct size.
        // This avoids allocating a new bool array on every single received packet, greatly reducing GC pressure.
        if (AckField.Length != ConnectionManager.AckSize) {
            AckField = new bool[ConnectionManager.AckSize];
        }

        var ackFieldInt = packet.ReadULong();
        ulong currentFieldValue = 1;
        for (var i = 0; i < ConnectionManager.AckSize; i++) {
            AckField[i] = (ackFieldInt & currentFieldValue) != 0;

            currentFieldValue *= 2;
        }
    }

    /// <inheritdoc />
    public override void CreatePacket(Packet packet) {
        WriteHeaders(packet);

        base.CreatePacket(packet);
        OwnLength = packet.Length;
        ContainsOwnReliableData = ContainsReliableData;

        // Put the length of the resend data as an ushort in the packet
        var resendLength = (ushort) _resendPacketData.Count;
        if (_resendPacketData.Count > ushort.MaxValue) {
            resendLength = ushort.MaxValue;

            Logger.Error("Length of resend packet data dictionary does not fit in ushort");
        }

        packet.Write(resendLength);

        // Add each entry of lost data to resend to the packet
        foreach (var seqPacketDataPair in _resendPacketData) {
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
        resendLength = (ushort) _resendAddonPacketData.Count;
        if (_resendAddonPacketData.Count > ushort.MaxValue) {
            resendLength = ushort.MaxValue;

            Logger.Error("Length of addon resend packet data dictionary does not fit in ushort");
        }

        packet.Write(resendLength);

        // Add each entry of lost addon data to resend to the packet
        foreach (var seqAddonDictPair in _resendAddonPacketData) {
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

        packet.WriteLength();
    }

    /// <inheritdoc />
    public override bool ReadPacket(Packet packet) {
        // TODO: maybe get rid of exception catching in packet reading and rely on bool return values for all
        // packet reading methods (including Packet class)
        try {
            ReadHeaders(packet);
        } catch (Exception e) {
            Logger.Debug($"Exception while reading headers of packet:\n{e}");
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
                _resendPacketData[seq] = packetData;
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
                _resendAddonPacketData[seq] = addonDataDict;
            }
        } catch (Exception e) {
            Logger.Debug($"Exception while reading update packet resend data:\n{e}");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Set the reliable packet data contained in the lost packet as resend data in this one.
    /// </summary>
    /// <param name="lostPacket">The update packet instance that was lost.</param>
    public void SetLostReliableData(UpdatePacket<TPacketId> lostPacket) {
        // (0.3.49) What it resent for others goes out again under their own numbers: under this one's, whoever had got it
        // by then could not tell. What it only carried is another packet's to resend.
        foreach (var (seq, data) in lostPacket._resendPacketData) {
            if (!lostPacket._carried.Contains(seq) && !_resendPacketData.ContainsKey(seq)) _resendPacketData[seq] = data;
        }

        foreach (var (seq, data) in lostPacket._resendAddonPacketData) {
            if (!lostPacket._carried.Contains(seq) && !_resendAddonPacketData.ContainsKey(seq)) _resendAddonPacketData[seq] = data;
        }

        // Retrieve the lost packet data
        var lostPacketData = lostPacket.NormalPacketData;

        // Finally, put the packet data dictionary in the resend dictionary keyed by its sequence number
        var reliablePacketData = CopyReliableDataDict(
            lostPacketData,
            t => NormalPacketData.ContainsKey(t)
        );

        foreach (var (packetId, lostData) in lostPacketData) {
            if (lostData is not PacketDataCollection<ReliableEntityUpdate> lostEntityUpdates
                || !NormalPacketData.TryGetValue(packetId, out var currentData)
                || currentData is not PacketDataCollection<ReliableEntityUpdate> currentEntityUpdates) {
                continue;
            }

            var resendEntityUpdates = new PacketDataCollection<ReliableEntityUpdate>();
            var currentHostFsmDataByEntity = new Dictionary<ushort, IReadOnlyDictionary<byte, EntityHostFsmData>>();

            foreach (var currentEntityUpdate in currentEntityUpdates.DataInstances) {
                var reliableEntityUpdate = (ReliableEntityUpdate) currentEntityUpdate;
                if (reliableEntityUpdate.UpdateTypes.Contains(EntityUpdateType.HostFsm)) {
                    currentHostFsmDataByEntity[reliableEntityUpdate.Id] = reliableEntityUpdate.HostFsmData;
                }
            }

            foreach (var lostEntityUpdate in lostEntityUpdates.DataInstances) {
                var reliableEntityUpdate = (ReliableEntityUpdate) lostEntityUpdate;
                if (!currentHostFsmDataByEntity.TryGetValue(reliableEntityUpdate.Id, out var newerHostFsmData)
                    || !reliableEntityUpdate.UpdateTypes.Contains(EntityUpdateType.HostFsm)) {
                    resendEntityUpdates.DataInstances.Add(reliableEntityUpdate);
                    continue;
                }

                var reliableCopy = reliableEntityUpdate.CloneWithoutSupersededHostFsm(newerHostFsmData);
                if (reliableCopy != null) {
                    resendEntityUpdates.DataInstances.Add(reliableCopy);
                }
            }

            if (resendEntityUpdates.DataInstances.Count > 0) {
                reliablePacketData[packetId] = resendEntityUpdates;
            } else {
                reliablePacketData.Remove(packetId);
            }
        }

        _resendPacketData[lostPacket.Sequence] = reliablePacketData;

        // Put the addon data dictionary in the resend dictionary keyed by its sequence number
        _resendAddonPacketData[lostPacket.Sequence] = CopyReliableAddonData(lostPacket.AddonPacketData);
    }

    /// <summary>
    /// (0.3.49) Carry the reliable data of a packet sent just before this one. If that one was lost, its data is here a
    /// moment later and still before anything newer; resent only once it is known to be lost (twice the round trip), it
    /// came behind what followed it. Whoever got that packet drops this (<see cref="DropDuplicateResendData"/>).
    /// </summary>
    public void Carry(UpdatePacket<TPacketId> sent) {
        _carried.Add(sent.Sequence);
        _resendPacketData[sent.Sequence] = CopyReliableDataDict(sent.NormalPacketData, _ => false);
        _resendAddonPacketData[sent.Sequence] = CopyReliableAddonData(sent.AddonPacketData);
    }

    /// <summary>(0.3.49) All data this packet was sent with, but for what it only carried.</summary>
    public IEnumerable<IPacketData> SentData() => NormalPacketData.Values.Concat(
        _resendPacketData.Where(resent => !_carried.Contains(resent.Key)).SelectMany(resent => resent.Value.Values));

    /// <summary>(0.3.52) Whether this packet brings again what is known to be lost.</summary>
    public bool Resends => _resendPacketData.Keys.Concat(_resendAddonPacketData.Keys).Any(sequence => !_carried.Contains(sequence));

    /// <summary>(0.3.49) The numbers of the lost packets whose data came with this one.</summary>
    public IEnumerable<ushort> Recovered => _resendPacketData.Keys;

    /// <summary>(0.3.49) Drop this packet's own data: a later one already brought it.</summary>
    public void DropOwnData() {
        NormalPacketData.Clear();
        AddonPacketData.Clear();
    }

    private Dictionary<byte, AddonPacketData> CopyReliableAddonData(Dictionary<byte, AddonPacketData> lostAddonData) {
        // Create a new dictionary of addon data in which we store all reliable data from the lost packet
        // for all addons in the dictionary
        var toResendAddonData = new Dictionary<byte, AddonPacketData>();

        foreach (var idLostDataPair in lostAddonData) {
            var addonId = idLostDataPair.Key;
            var addonPacketData = idLostDataPair.Value;

            // Construct a new AddonPacketData instance that holds the reliable data only
            var newAddonPacketData = addonPacketData.GetEmptyCopy();
            newAddonPacketData.PacketData = CopyReliableDataDict(
                addonPacketData.PacketData,
                rawPacketId =>
                    AddonPacketData.TryGetValue(addonId, out var existingAddonData)
                    && existingAddonData.PacketData.ContainsKey(rawPacketId)
            );

            toResendAddonData[addonId] = newAddonPacketData;
        }

        return toResendAddonData;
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

        // Iteratively add the resent packet data, but make sure to merge it with existing data
        foreach (var resentPacketData in NewestFirst(_resendPacketData)) {
            AddResendData(resentPacketData, CachedAllPacketData!);
        }
    }

    /// <inheritdoc />
    protected override void CacheAddonPacketData() {
        base.CacheAddonPacketData();

        // Iteratively add the resent addon data, but make sure to merge it with existing data
        foreach (var resentAddonData in NewestFirst(_resendAddonPacketData)) {
            foreach (var addonIdDataPair in resentAddonData) {
                var addonId = addonIdDataPair.Key;
                var addonPacketData = addonIdDataPair.Value;

                if (CachedAllAddonData!.TryGetValue(addonId, out var existingAddonPacketData)) {
                    AddResendData(addonPacketData.PacketData, existingAddonPacketData.PacketData);
                } else {
                    CachedAllAddonData[addonId] = addonPacketData;
                }
            }
        }

        IsAddonDataCached = true;
    }

    private IEnumerable<T> NewestFirst<T>(Dictionary<ushort, T> resent) =>
        resent.OrderBy(data => (ushort) (Sequence - data.Key)).Select(data => data.Value);

    /// <summary>
    /// Add resent data to the cached data, merging collections, the resent before what is there: it is older (0.3.49: it
    /// went behind, and was applied over the newer). Other data already there is newer and stays.
    /// </summary>
    private static void AddResendData<TKey>(
        Dictionary<TKey, IPacketData> dataDict,
        Dictionary<TKey, IPacketData> cachedData
    ) {
        foreach (var packetIdDataPair in dataDict) {
            // Get the ID and the data itself
            var packetId = packetIdDataPair.Key;
            var packetData = packetIdDataPair.Value;

            // Check whether for this ID there already exists data
            if (cachedData.TryGetValue(packetId, out var existingPacketData)) {
                // If the existing data is a PacketDataCollection, we can simply add all the data instance to it
                // If not, we simply discard the resent data, since it is older
                if (existingPacketData is RawPacketDataCollection existingPacketDataCollection
                    && packetData is RawPacketDataCollection packetDataCollection) {
                    existingPacketDataCollection.DataInstances.InsertRange(0, packetDataCollection.DataInstances);
                }
            } else {
                // If no data exists for this ID, we can simply set the resent data for that key
                cachedData[packetId] = packetData;
            }
        }
    }

    /// <summary>
    /// Drops resend data that is duplicate, i.e. that we already received in an earlier packet.
    /// Optimized to minimize iterations and avoid allocations when possible.
    /// </summary>
    /// <param name="receivedSequenceNumbers">A list containing sequence numbers that were already
    /// received. Uses List for efficient linear iteration.</param>
    public void DropDuplicateResendData(List<ushort> receivedSequenceNumbers) {
        // Handle packet data duplicates
        if (_resendPacketData.Count > 0) {
            foreach (var seq in receivedSequenceNumbers) {
                _resendPacketData.Remove(seq);
            }
        }

        // Handle addon data duplicates
        if (_resendAddonPacketData.Count > 0) {
            foreach (var seq in receivedSequenceNumbers) {
                _resendAddonPacketData.Remove(seq);
            }
        }
    }
}
