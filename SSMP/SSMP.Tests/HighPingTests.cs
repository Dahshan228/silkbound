using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using SSMP.Networking;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using SSMP.Networking.Transport.Common;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (issue #18) The real update managers of a host and a friend 240 ms away, nothing lost on the way. The host took its
/// round trip for next to nothing and every packet for lost: all its reliable data went out again in each packet, more
/// every time, until the friend timed out.
/// </summary>
public class HighPingTests {
    private const int OneWayMillis = 120;

    private enum Id : byte { Reliable }

    private class Reliable : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) => packet.Write((byte) 1);
        public void ReadData(IPacket packet) => packet.ReadByte();
    }

    private class TestPacket : UpdatePacket<Id> {
        protected override IPacketData InstantiatePacketDataFromId(Id packetId) => new PacketDataCollection<Reliable>();
    }

    private class Peer : UpdateManager<TestPacket, Id> {
        public int Resends;

        public override void ResendReliableData(TestPacket lostPacket) {
            Interlocked.Increment(ref Resends);
            lock (Lock) CurrentUpdatePacket.SetLostReliableData(lostPacket);
        }

        public void SendReliableData() {
            lock (Lock) {
                if (!CurrentUpdatePacket.TryGetSendingPacketData(Id.Reliable, out var data)) {
                    CurrentUpdatePacket.SetSendingPacketData(Id.Reliable, data = new PacketDataCollection<Reliable>());
                }

                ((PacketDataCollection<Reliable>) data).DataInstances.Add(new Reliable());
            }
        }
    }

    private class Line : IEncryptedTransport {
        private readonly ConcurrentQueue<(long At, byte[] Data)> _onTheWay = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public event Action<byte[], int>? DataReceivedEvent { add { } remove { } }
        public bool RequiresReliability => true;
        public bool RequiresSequencing => true;
        public int MaxPacketSize => 1200;
        public void Connect(string address, int port) { }
        public void Disconnect() { }

        public void Send(byte[] buffer, int offset, int length) =>
            _onTheWay.Enqueue((_clock.ElapsedMilliseconds + OneWayMillis, buffer.AsSpan(offset, length).ToArray()));

        public bool Deliver(Peer to) {
            var any = false;
            while (_onTheWay.TryPeek(out var next) && next.At <= _clock.ElapsedMilliseconds && _onTheWay.TryDequeue(out next)) {
                var packet = new TestPacket();
                Assert.True(packet.ReadPacket(new Packet(next.Data[2..])));
                to.OnReceivePacket<TestPacket, Id>(packet);
                any = true;
            }

            return any;
        }
    }

    [Fact]
    public void Nothing_is_sent_again_to_a_friend_240_ms_away_when_nothing_was_lost() {
        Line toFriend = new(), toHost = new();
        Peer host = new() { Transport = toFriend }, friend = new() { Transport = toHost };
        friend.StartUpdates();
        var hosting = false; // the host's side starts at the friend's first packet, as NetServer's does
        try {
            for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 3000; Thread.Sleep(5)) {
                if (toHost.Deliver(host) && !hosting) {
                    host.StartUpdates();
                    hosting = true;
                }

                toFriend.Deliver(friend);
                host.SendReliableData();
                friend.SendReliableData();
            }
        } finally {
            host.StopUpdates();
            friend.StopUpdates();
        }

        Assert.InRange(host.AverageRtt, 2 * OneWayMillis - 5, 400);
        Assert.InRange(friend.AverageRtt, 2 * OneWayMillis - 5, 400);
        Assert.InRange(host.Resends, 0, 5);
        Assert.InRange(friend.Resends, 0, 5);
    }
}
