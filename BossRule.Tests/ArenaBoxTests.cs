using Xunit;

namespace BossRule.Tests;

public class ArenaBoxTests {
    [Fact]
    public void A_friend_past_a_gate_is_out_though_the_camera_area_reaches_there() { // Greymoor_04
        var inside = ArenaBox.Inside([new(17, 23, 8, 19)], [new(-12, 50, 7, 22)], [37, 3])!.Value;
        Assert.True(inside.Holds(30, 10));
        Assert.True(inside.Holds(6, 10));
        Assert.False(inside.Holds(3, 10));
        Assert.False(inside.Holds(36, 10));
        Assert.False(inside.Holds(45, 10));
    }

    [Fact]
    public void A_gate_at_the_trigger_leaves_the_whole_trigger_in() => // Slab_23
        Assert.True(ArenaBox.Inside([new(95, 101, 7, 22)], [new(56, 148, 5, 29)], [102, 100, 54, 55])!.Value.Holds(101, 9));

    [Fact]
    public void Without_a_trigger_the_floor_gates_do_not_cut_it() { // Cog_10_Destroyed, Song_04
        Assert.True(ArenaBox.Inside([], [new(1, 27, 78, 91)], [15, 16])!.Value.Holds(25, 77.4f));
        Assert.False(ArenaBox.Inside([], [new(37, 80, 1, 20)], [39, 76])!.Value.Holds(78, 5));
    }

    [Fact]
    public void With_no_area_it_is_the_side_of_the_gates_its_enemies_are_on() {
        var servant = ArenaBox.Beside([26], [42])!.Value; // Bone_Steel_Servant
        Assert.True(servant.Holds(24, 5));
        Assert.False(servant.Holds(41, 6));
        Assert.False(servant.Holds(128, 28));
        var roaches = ArenaBox.Beside([117, 81], [3, 126])!.Value; // Dust_03
        Assert.True(roaches.Holds(60, 10));
        Assert.False(roaches.Holds(126, 40));
        Assert.False(roaches.Holds(1, 12));
        Assert.Null(ArenaBox.Beside([26], []));
        Assert.Null(ArenaBox.Beside([], [42]));
    }
}
