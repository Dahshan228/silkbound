using System.Collections.Generic;
using SSMP.Game.Client.Entity.Component;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (0.3.49) A lost packet's entity data comes again behind newer data (Lace's slash hurt the watcher after it had ended).
/// </summary>
public class NewestDataTests {
    private readonly Dictionary<EntityComponentType, (ushort, ushort)> _newest = new();

    private bool Applied(EntityComponentType type, ushort order, ushort sender = 1) =>
        !UpdateOrder.Overtaken(_newest, new EntityNetworkData { Type = type, Order = order, SenderId = sender });

    [Fact]
    public void An_older_state_behind_a_newer_one_is_dropped() {
        Assert.True(Applied(EntityComponentType.MeshRenderer, 7));
        Assert.False(Applied(EntityComponentType.MeshRenderer, 6));
        Assert.False(Applied(EntityComponentType.MeshRenderer, 7));
        Assert.True(Applied(EntityComponentType.MeshRenderer, 8));
        Assert.True(Applied(EntityComponentType.Collider, 6));   // another type has its own newest
    }

    [Fact]
    public void Another_players_numbers_start_anew() {
        Assert.True(Applied(EntityComponentType.Collider, 50));
        Assert.True(Applied(EntityComponentType.Collider, 3, sender: 2));
        Assert.True(Applied(EntityComponentType.Collider, 4, sender: 2));
    }

    [Fact]
    public void The_numbers_go_round() {
        Assert.True(Applied(EntityComponentType.Rotation, ushort.MaxValue));
        Assert.True(Applied(EntityComponentType.Rotation, 0));
        Assert.False(Applied(EntityComponentType.Rotation, ushort.MaxValue));
    }

    [Fact]
    public void What_happened_counts_whenever_it_comes() {
        foreach (var type in new[] { EntityComponentType.Fsm, EntityComponentType.Death, EntityComponentType.Health, EntityComponentType.Music }) {
            Assert.True(Applied(type, 7));
            Assert.True(Applied(type, 6));
        }
    }

    [Fact]
    public void The_number_goes_with_the_data() {
        var data = new EntityNetworkData { Type = EntityComponentType.Tint, SenderId = 2, Order = 513 };
        data.Packet.Write((byte) 9);
        var raw = new Packet();
        data.Clone().WriteData(raw);
        var read = new EntityNetworkData();
        read.ReadData(new Packet(raw.ToArray()));
        Assert.Equal((EntityComponentType.Tint, (ushort) 2, (ushort) 513, (byte) 9),
            (read.Type, read.SenderId, read.Order, read.Packet.ReadByte()));
    }
}
