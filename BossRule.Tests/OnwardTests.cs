using Xunit;

namespace BossRule.Tests;

public class OnwardTests {
    // Dock_09's first fight: Battle Gate (2), toward right1, shut only at the fight's start, so it stayed open while the
    // fight waited for a player still on the way (round three's walk-past sweep)
    private static readonly BossOnward[] Dock09 = { new("Boss Scene/Gates/Battle Gate (2)", new[] { "left1" }) };

    [Fact]
    public void A_held_fight_shuts_what_is_onward_from_the_door_its_hero_came_in_by() =>
        Assert.Equal(new[] { "Boss Scene/Gates/Battle Gate (2)" }, Onward.Shut(Dock09, "left1"));

    // the second player's game holds the start too (the first player's copy stands in its range): its player, at the
    // same door, keeps its way in open, since only what is onward from that door is shut (the review's Critical)
    [Fact]
    public void Nothing_named_for_another_door_is_shut() => Assert.Empty(Onward.Shut(Dock09, "right1"));

    [Fact]
    public void Without_a_known_way_in_nothing_is_shut() => Assert.Empty(Onward.Shut(Dock09, null));

    // (0.3.49) Room_Forge's gates: whoever waited for a friend inside could walk on out of the other one
    private static readonly (float, float)[] Forge = { (58.5f, 8.8f), (89.5f, 8.8f) };

    [Fact]
    public void A_waiting_arena_shuts_the_gate_ahead_and_keeps_the_way_in() {
        Assert.Equal(new[] { 1 }, Onward.Ahead(Forge, new[] { (40f, 7f), (58f, 7f), (67.6f, 7f) }));
        Assert.Equal(new[] { 0 }, Onward.Ahead(Forge, new[] { (120f, 7f), (90f, 7f), (80.7f, 7f) }));
        Assert.Equal(new[] { 1 }, Onward.Ahead(Forge, new[] { (90f, 7f), (58f, 7f), (67.6f, 7f) }));   // the last one counts
    }

    [Fact]
    public void The_path_tells_the_way_in_where_the_start_is_by_the_far_gate() =>   // Slab_23
        Assert.Equal(new[] { 0, 1 }, Onward.Ahead(new[] { (101.9f, 9.4f), (100.5f, 9.4f), (53.7f, 10.4f), (55.1f, 10.4f) },
            new[] { (40f, 9f), (54f, 9f), (75f, 9f), (95.3f, 9f) }));

    [Fact]
    public void Gates_beside_the_way_in_stay_open_and_a_roofs_shuts() {
        Assert.Equal(new[] { 1 }, Onward.Ahead(new[] { (27.4f, 37.9f), (61.3f, 37.9f), (27.4f, 45.9f) }, new[] { (27f, 36f), (42f, 36f) }));   // Dock_03c
        Assert.Equal(new[] { 1, 2 }, Onward.Ahead(new[] { (10.9f, 4.8f), (28.2f, -9.5f), (28.4f, 17.1f) }, new[] { (11f, 4f), (28f, 4f) }));   // Shellwood_01b
        Assert.Empty(Onward.Ahead(new[] { (17.9f, 22f), (22.3f, 22.2f) }, new[] { (18f, 21f), (22f, 21f), (32f, 21f) }));   // Bone_18
    }

    [Fact]
    public void One_who_went_by_no_gate_leaves_where_there_is_none() =>
        Assert.Equal(new[] { 0 }, Onward.Ahead(new[] { (26.6f, 21.7f) }, new[] { (1f, 20f), (8f, 20f) }));   // Weave_03
}
