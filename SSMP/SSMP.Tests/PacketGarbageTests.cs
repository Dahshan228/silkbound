using System;
using SSMP.Math;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using Xunit;
using Xunit.Abstractions;

namespace SSMP.Tests;

/// <summary>
/// (0.3.52) What an update packet leaves for the collector, 60 of them a second to and from each player: the game stops for
/// some 80 ms to collect it, and did every 80 seconds while hosting.
/// </summary>
public class PacketGarbageTests(ITestOutputHelper output) {
    private enum Id : byte { Slice, SliceAck, Player, Map, Spawn, Entities, Reliable, Enter, Leave, Chat, Save, Settings }

    private class TestPacket : UpdatePacket<Id> {
        protected override IPacketData InstantiatePacketDataFromId(Id packetId) => packetId == Id.Entities
            ? new PacketDataCollection<EntityUpdate>()
            : new PacketDataCollection<ReliableEntityUpdate>();
    }

    [Fact]
    public void LittleIsLeftPerPacket() {
        byte[] bytes = null!;
        TestPacket sent = null!;
        var fresh = Of(() => new TestPacket());
        var filled = Of(() => sent = Filled());
        var written = Of(() => {
            var raw = new Packet();
            sent.CreatePacket(raw);
            bytes = raw.ToArray();
        });
        var carrying = Of(() => {
            var packet = new TestPacket();
            for (ushort i = 1; i <= 3; i++) {
                sent.Sequence = i;
                packet.Carry(sent);
            }
        });
        var read = Of(() => Read(bytes));
        var used = Of(() => Read(bytes).GetPacketData());
        output.WriteLine($"new {fresh} filled {filled} written {written} carrying {carrying} read {read} used {used} length {bytes.Length}");
        Assert.InRange(fresh + written + used, 0, 8000);
    }

    private static TestPacket Read(byte[] bytes) {
        var packet = new TestPacket();
        Assert.True(packet.ReadPacket(new Packet(bytes, 2, bytes.Length - 2)));
        return packet;
    }

    private static TestPacket Filled() {
        var packet = new TestPacket { Sequence = 5 };
        var moved = new PacketDataCollection<EntityUpdate>();
        for (ushort i = 0; i < 15; i++) {
            var update = new EntityUpdate { Id = i, Position = new Vector2(i, 2) };
            update.UpdateTypes.Add(EntityUpdateType.Position);
            moved.DataInstances.Add(update);
        }

        var data = new PacketDataCollection<ReliableEntityUpdate>();
        for (ushort i = 0; i < 2; i++) {
            var update = new ReliableEntityUpdate { Id = i };
            update.UpdateTypes.Add(EntityUpdateType.Active);
            data.DataInstances.Add(update);
        }

        packet.SetSendingPacketData(Id.Entities, moved);
        packet.SetSendingPacketData(Id.Reliable, data);
        return packet;
    }

    private static long Of(Func<object> step) => Of(() => { step(); });

    private static long Of(Action step) {
        for (var i = 0; i < 50; i++) step();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) step();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / 100;
    }
}
