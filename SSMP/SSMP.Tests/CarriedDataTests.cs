using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using SSMP.Networking;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using SSMP.Networking.Transport.Common;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (0.3.49) Two real update managers 40 ms apart, packets lost on the way to the friend: what the host sends reliably comes
/// once each, and in order when no more were lost in a row than the next ones carry.
/// </summary>
public class CarriedDataTests {
    private enum Id : byte { Numbers }

    private class Number : IPacketData {
        public ushort Value;
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) => packet.Write(Value);
        public void ReadData(IPacket packet) => Value = packet.ReadUShort();
    }

    private class TestPacket : UpdatePacket<Id> {
        protected override IPacketData InstantiatePacketDataFromId(Id packetId) => new PacketDataCollection<Number>();
    }

    private class Peer : UpdateManager<TestPacket, Id> {
        public override void ResendReliableData(TestPacket lostPacket) {
            lock (Lock) CurrentUpdatePacket.SetLostReliableData(lostPacket);
        }

        public void SendNumber(ushort value) {
            lock (Lock) {
                if (!CurrentUpdatePacket.TryGetSendingPacketData(Id.Numbers, out var data)) {
                    CurrentUpdatePacket.SetSendingPacketData(Id.Numbers, data = new PacketDataCollection<Number>());
                }

                ((PacketDataCollection<Number>) data).DataInstances.Add(new Number { Value = value });
            }
        }
    }

    /// <summary>When each packet comes, by its place in the line: null for one lost.</summary>
    private class Line(Func<int, int?> delay) : IEncryptedTransport {
        private readonly List<(long At, byte[] Data)> _onTheWay = [];
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private int _sent;

        public event Action<byte[], int>? DataReceivedEvent { add { } remove { } }
        public bool RequiresReliability => true;
        public bool RequiresSequencing => true;
        public int MaxPacketSize => 1200;
        public void Connect(string address, int port) { }
        public void Disconnect() { }

        public void Send(byte[] buffer, int offset, int length) {
            lock (_onTheWay) {
                if (delay(_sent++) is { } ms) _onTheWay.Add((_clock.ElapsedMilliseconds + ms, buffer.AsSpan(offset, length).ToArray()));
            }
        }

        public IEnumerable<ushort> Deliver(Peer to) {
            (long At, byte[] Data)[] come;
            lock (_onTheWay) {
                come = _onTheWay.Where(p => p.At <= _clock.ElapsedMilliseconds).OrderBy(p => p.At).ToArray();
                _onTheWay.RemoveAll(p => come.Contains(p));
            }

            foreach (var (_, data) in come) {
                var packet = new TestPacket();
                Assert.True(packet.ReadPacket(new Packet(data[2..])));
                to.OnReceivePacket<TestPacket, Id>(packet);
                if (!packet.GetPacketData().TryGetValue(Id.Numbers, out var numbers)) continue;
                foreach (var number in ((PacketDataCollection<Number>) numbers).DataInstances) yield return ((Number) number).Value;
            }
        }
    }

    private static (int Sent, List<ushort> Came) Run(Func<int, int?> delay) {
        Line toFriend = new(delay), toHost = new(_ => 20);
        Peer host = new() { Transport = toFriend }, friend = new() { Transport = toHost };
        var came = new List<ushort>();
        ushort sent = 0;
        host.StartUpdates();
        friend.StartUpdates();
        try {
            for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 3000; Thread.Sleep(5)) {
                _ = toHost.Deliver(host).Count();
                if (clock.ElapsedMilliseconds < 1800) host.SendNumber(sent++);
                came.AddRange(toFriend.Deliver(friend));
            }
        } finally {
            host.StopUpdates();
            friend.StopUpdates();
        }

        Assert.True(sent > 50);
        return (sent, came);
    }

    private static ushort[] All(int sent) => Enumerable.Range(0, sent).Select(i => (ushort) i).ToArray();

    [Theory]
    [InlineData(4, 1)]
    [InlineData(10, 3)]
    public void What_is_lost_comes_in_order_with_the_next(int each, int inARow) {
        var (sent, came) = Run(i => i % each >= each - inARow ? null : 20);
        Assert.Equal(All(sent), came);
    }

    [Fact]
    public void One_that_is_only_late_is_not_taken_twice() {
        var (sent, came) = Run(i => i % 5 == 4 ? 60 : 20);
        Assert.Equal(All(sent), came);
    }

    [Fact]
    public void More_lost_in_a_row_are_sent_again_once_each() {
        var (sent, came) = Run(i => i % 30 >= 22 ? null : 20);
        Assert.Equal(All(sent), came.Order());
    }

    /// <summary>
    /// (0.3.52) The packet that sends lost data again is lost too, while the next ones bring its own: it counted as come,
    /// and what it sent again never came. A friend stood in a boss's arena without the boss.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void What_is_sent_again_and_lost_again_still_comes(int seed) {
        var random = new Random(seed);
        var (sent, came) = Run(i => i < 90 && random.NextDouble() < 0.5 ? null : 20);
        Assert.Equal(All(sent), came.Distinct().Order());
    }
}
