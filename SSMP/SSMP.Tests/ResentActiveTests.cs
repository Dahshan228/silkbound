using System.Linq;
using SSMP.Networking;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (issue #15) A dead enemy is sent as shown, then as hidden; the first packet is lost and goes out again behind the
/// second. It must not show the enemy again.
/// </summary>
public class ResentActiveTests {
    private enum Id : byte { Entities }

    private class TestPacket : UpdatePacket<Id> {
        protected override IPacketData InstantiatePacketDataFromId(Id packetId) =>
            new PacketDataCollection<ReliableEntityUpdate>();
    }

    private class Sender : UpdateManager<TestPacket, Id> {
        public TestPacket Send(params (ushort Entity, bool Active)[] entities) {
            var data = new PacketDataCollection<ReliableEntityUpdate>();
            foreach (var (entity, active) in entities) {
                var update = new ReliableEntityUpdate { Id = entity, IsActive = active };
                update.UpdateTypes.Add(EntityUpdateType.Active);
                data.DataInstances.Add(update);
                NoteActive(entity, active);
            }

            var packet = new TestPacket();
            packet.SetSendingPacketData(Id.Entities, data);
            return packet;
        }

        public override void ResendReliableData(TestPacket lostPacket) {
            RefreshActive(lostPacket);
            CurrentUpdatePacket.SetLostReliableData(lostPacket);
        }

        public (ushort, bool)[] Arrives() {
            var raw = new Packet();
            CurrentUpdatePacket.CreatePacket(raw);
            var packet = new TestPacket();
            Assert.True(packet.ReadPacket(new Packet(raw.ToArray()[2..])));
            return ((PacketDataCollection<ReliableEntityUpdate>) packet.GetPacketData()[Id.Entities]).DataInstances
                .Cast<ReliableEntityUpdate>().Select(u => (u.Id, u.IsActive)).ToArray();
        }
    }

    [Fact]
    public void A_lost_shown_sent_again_behind_a_hidden_says_hidden() {
        var sender = new Sender();
        var lost = sender.Send((5, true), (6, true));
        sender.Send((5, false));
        sender.ResendReliableData(lost);
        Assert.Equal([((ushort) 5, false), ((ushort) 6, true)], sender.Arrives());
    }
}
