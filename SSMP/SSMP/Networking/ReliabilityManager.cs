using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using SSMP.Networking.Packet.Update;

namespace SSMP.Networking;

/// <summary>
/// Manages packet reliability by detecting lost packets and triggering resends.
/// Uses RttTracker for RTT-based loss detection.
/// </summary>
internal class ReliabilityManager<TOutgoing, TPacketId>(
    UpdateManager<TOutgoing, TPacketId> updateManager,
    RttTracker rttTracker
)
    where TOutgoing : UpdatePacket<TPacketId>, new()
    where TPacketId : Enum {
    private readonly ConcurrentDictionary<ushort, TrackedPacket> _sentPackets = new();

    /// <summary>
    /// Records that a packet was sent for reliability tracking.
    /// </summary>
    public void OnSendPacket(ushort sequence, TOutgoing packet) {
        CheckForLostPackets();
        _sentPackets[sequence] = new TrackedPacket { Packet = packet };
    }

    /// <summary>
    /// Records that an ACK was received, removing the packet from tracking.
    /// </summary>
    public void OnAckReceived(ushort sequence) {
        _sentPackets.TryRemove(sequence, out _);
    }

    /// <summary>(0.3.55) The packets not known to have arrived, oldest first.</summary>
    public List<TOutgoing> Unacknowledged() =>
        _sentPackets.Values.OrderBy(tracked => tracked.Timestamp).Select(tracked => tracked.Packet).ToList();

    /// <summary>
    /// Checks all sent packets for those exceeding maximum expected RTT.
    /// Marks them as lost and resends reliable data if needed.
    /// </summary>
    private void CheckForLostPackets() {
        var maxExpectedRtt = rttTracker.MaximumExpectedRtt;
        long currentTimestamp = Stopwatch.GetTimestamp();

        foreach (var tracked in _sentPackets.Values) {
            long elapsedTicks = currentTimestamp - tracked.Timestamp;
            long elapsedMs = elapsedTicks * 1000 / Stopwatch.Frequency;

            if (tracked.Lost || elapsedMs <= maxExpectedRtt) {
                continue;
            }

            // Its round trip is still measured if it is acknowledged after all: with only the quick ones counted, an average
            // that was too low stayed so, and every packet was sent again for good (issue #18: a friend over 200 ms away
            // timed out)
            tracked.Lost = true;
            if (tracked.Packet.ContainsReliableData) {
                updateManager.ResendReliableData(tracked.Packet);
            }
        }
    }

    /// <summary>
    /// Tracks a sent packet with its stopwatch and lost status.
    /// </summary>
    private class TrackedPacket {
        public TOutgoing Packet { get; init; } = null!;
        public long Timestamp { get; } = Stopwatch.GetTimestamp();
        public bool Lost { get; set; }
    }
}
