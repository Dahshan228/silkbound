using Xunit;

namespace BossRule.Tests;

// (Silkbound) The Town Assault's cannon barrage (ActivateRandomChildrenTimer) is the scene host's: the impacts its timer
// turned on since the last look go to the other games, which turn on the same ones
public class RandomChildrenTests {
    [Fact]
    public void Only_children_turned_on_since_the_last_look_are_told() =>
        Assert.Equal("1,3", RandomPicks.TurnedOn(new[] { false, false, true, false }, new[] { false, true, true, true }));

    [Fact]
    public void Nothing_new_tells_nothing() =>
        Assert.Equal("", RandomPicks.TurnedOn(new[] { true, false }, new[] { false, false }));

    // a room's children can change in number (a pooled one parented in): a child the last look never saw counts as off
    [Fact]
    public void A_child_new_since_the_last_look_counts_as_off_before() =>
        Assert.Equal("2", RandomPicks.TurnedOn(new[] { false, false }, new[] { false, false, true }));

    [Fact]
    public void The_told_children_are_read_back_skipping_what_this_game_lacks() =>
        Assert.Equal(new[] { 1, 3 }, RandomPicks.Indices("1,3,x,-2", 4));
}
