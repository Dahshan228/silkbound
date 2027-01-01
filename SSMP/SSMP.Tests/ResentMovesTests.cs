using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Entity.Component;
using SSMP.Networking;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (0.3.55) An enemy jumps (state 1), then digs itself in (state 2); the first packet is lost and goes out again behind the
/// second. It must not put the enemy back in its jump. And what may not have arrived is said again as the enemy changes hands.
/// </summary>
public class ResentMovesTests {
    private enum Id : byte { Entities }

    private class TestPacket : UpdatePacket<Id> {
        protected override IPacketData InstantiatePacketDataFromId(Id packetId) => new PacketDataCollection<ReliableEntityUpdate>();
    }

    private class Sender : UpdateManager<TestPacket, Id> {
        public TestPacket Send(ushort entity, byte? state, (byte, float)[] floats, params EntityNetworkData[] said) {
            var moves = new EntityHostFsmData();
            if (state is { } s) (_, moves.CurrentState) = (moves.Types.Add(EntityHostFsmData.Type.State), s);
            foreach (var (index, value) in floats) (_, moves.Floats[index]) = (moves.Types.Add(EntityHostFsmData.Type.Floats), value);
            var update = new ReliableEntityUpdate { Id = entity };
            update.UpdateTypes.Add(EntityUpdateType.HostFsm);
            update.HostFsmData[0] = moves;
            if (said.Length > 0) update.UpdateTypes.Add(EntityUpdateType.Data);
            update.GenericData.AddRange(said);
            NoteMoves(entity, 0, moves);
            var data = new PacketDataCollection<ReliableEntityUpdate>();
            data.DataInstances.Add(update);
            var packet = new TestPacket();
            packet.SetSendingPacketData(Id.Entities, data);
            return packet;
        }

        public override void ResendReliableData(TestPacket lostPacket) {
            RefreshActive(lostPacket);
            CurrentUpdatePacket.SetLostReliableData(lostPacket);
        }

        public EntityHostFsmData Arrives() {
            var raw = new Packet();
            CurrentUpdatePacket.CreatePacket(raw);
            var packet = new TestPacket();
            Assert.True(packet.ReadPacket(new Packet(raw.ToArray()[2..])));
            return ((PacketDataCollection<ReliableEntityUpdate>) packet.GetPacketData()[Id.Entities]).DataInstances
                .Cast<ReliableEntityUpdate>().Single().HostFsmData[0];
        }

        public (List<(ushort, EntityHostFsmData)> Moves, List<(ushort, EntityNetworkData)> State) Again(ushort? only, params TestPacket[] sent) {
            var moves = new List<(ushort, EntityHostFsmData)>();
            var state = new List<(ushort, EntityNetworkData)>();
            SayAgain(sent.ToList(), (id, _, data) => moves.Add((id, data)), (id, data) => state.Add((id, data)), only);
            return (moves, state);
        }
    }

    [Fact]
    public void A_lost_move_sent_again_behind_a_newer_one_says_the_newer() {
        var sender = new Sender();
        var lost = sender.Send(5, 1, [(0, 1f), (1, 1f)]);
        sender.Send(5, 2, [(0, 2f), (2, 2f)]);
        sender.ResendReliableData(lost);
        var arrived = sender.Arrives();
        Assert.Equal(2, arrived.CurrentState);
        Assert.Equal([(0, 2f), (1, 1f)], arrived.Floats.OrderBy(f => f.Key).Select(f => ((int) f.Key, f.Value)));   // and nothing it never told
    }

    [Fact]
    public void What_may_not_have_arrived_is_said_again_as_it_is_now() {
        EntityNetworkData Said(EntityComponentType type, ushort order) => new() { Type = type, Order = order };
        var sender = new Sender();
        var first = sender.Send(5, 1, [], Said(EntityComponentType.GravityScale, 1), Said(EntityComponentType.Fsm, 2));
        var second = sender.Send(5, 2, [], Said(EntityComponentType.GravityScale, 3));
        var other = sender.Send(6, 7, []);

        var (moves, state) = sender.Again(null, first, second, other);
        Assert.Equal([(5, 2), (5, 2), (6, 7)], moves.Select(m => ((int) m.Item1, (int) m.Item2.CurrentState)));
        var (id, said) = Assert.Single(state);   // the newest body, not what happened once
        Assert.Equal((5, EntityComponentType.GravityScale, 3), (id, said.Type, said.Order));

        Assert.All(sender.Again(5, first, second, other).Moves, m => Assert.Equal(5, m.Item1));
    }
}
