using System;
using SSMP.Networking.Packet;
using Xunit;

namespace SSMP.Tests;

/// <summary>Addon data that reaches a game before its addons have their IDs is read once they do.</summary>
public class KeptAddonDataTests {
    private enum Id { Ping }

    private class Ping : IPacketData {
        public byte Value;
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) => packet.Write(Value);
        public void ReadData(IPacket packet) => Value = packet.ReadByte();
    }

    // (each its own TPacketId, so its own AddonPacketInfoDict)
    private class Strict : BasePacket<Id> {
        protected override IPacketData InstantiatePacketDataFromId(Id packetId) => new Ping();
    }

    private class Keeping : Strict {
        protected override bool KeepsUnknownAddonData => true;
    }

    private static Packet Sent(params byte[] addons) {
        var sent = new Strict();
        sent.SetSendingPacketData(Id.Ping, new Ping { Value = 7 });
        foreach (var addon in addons) {
            var data = new AddonPacketData(3);
            data.PacketData[2] = new Ping { Value = (byte) (addon + 40) };
            sent.SetSendingAddonPacketData(addon, data);
        }

        var raw = new Packet();
        sent.CreatePacket(raw);
        return new Packet(raw.ToArray());
    }

    [Fact]
    public void IsReadOnceTheAddonsAreKnown() {
        Strict.AddonPacketInfoDict.Clear();
        var got = new Keeping();
        Assert.True(got.ReadPacket(Sent(0, 1, 9)));
        Assert.True(got.HasUnreadAddonData);
        // the rest of the packet is not held up
        Assert.Equal(7, ((Ping) got.GetPacketData()[Id.Ping]).Value);

        Strict.AddonPacketInfoDict[0] = Strict.AddonPacketInfoDict[1] = new AddonPacketInfo(_ => new Ping(), 3);
        got.ReadKeptAddonData();
        Assert.False(got.HasUnreadAddonData);
        var addons = got.GetAddonPacketData();
        Assert.Equal(40, ((Ping) addons[0].PacketData[2]).Value);
        Assert.Equal(41, ((Ping) addons[1].PacketData[2]).Value);
        Assert.Empty(addons[9].PacketData);   // no such addon here
    }

    [Fact]
    public void MakesThePacketMalformedWhereItIsNotKept() {
        Strict.AddonPacketInfoDict.Clear();
        Assert.False(new Strict().ReadPacket(Sent(0)));
    }

    [Fact]
    public void KnownAddonsAreReadAtOnce() {
        Strict.AddonPacketInfoDict[0] = new AddonPacketInfo(_ => new Ping(), 3);
        var got = new Keeping();
        Assert.True(got.ReadPacket(Sent(0)));
        Assert.False(got.HasUnreadAddonData);
        Assert.Equal(40, ((Ping) got.GetAddonPacketData()[0].PacketData[2]).Value);
    }
}
