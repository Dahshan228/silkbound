using Xunit;

namespace BossRule.Tests;

public class BossScalingTests {
    [Theory]
    [InlineData(1, 50, 0, 1.0f)]
    [InlineData(2, 50, 0, 1.5f)]
    [InlineData(4, 50, 0, 2.5f)]
    [InlineData(3, 30, 0, 1.6f)]
    [InlineData(3, 50, 200, 2.0f)]
    public void Multiplier_follows_players_or_the_fixed_value(int players, int perPlayer, int fixedPct, float expected) =>
        Assert.Equal(expected, BossScaling.Multiplier(players, perPlayer, fixedPct), 3);

    [Fact]
    public void Nobody_counted_in_is_no_less_than_one() =>
        Assert.Equal(1f, BossScaling.Multiplier(0, 50, 0), 3);

    [Theory]
    [InlineData(1, 50, 4f, 1f)]
    [InlineData(2, 50, 0f, 1.5f)]
    [InlineData(2, 50, 2f, 1.75f)]
    [InlineData(2, 50, 4f, 2f)]
    [InlineData(4, 50, 4f, 4f)]
    [InlineData(2, 0, 4f, 1f)]
    public void Void_enemies_grow_with_players_and_their_needles(int players, int perPlayer, float upgrades, float expected) =>
        Assert.Equal(expected, BossScaling.VoidMultiplier(players, perPlayer, upgrades), 3);

    [Fact]
    public void An_unhurt_void_enemy_is_raised_and_a_hurt_one_never_again() {
        var body = new VoidBody();
        Assert.Null(body.Raise(80, 80, 80));        // alone
        Assert.Equal(160, body.Raise(80, 80, 160)); // a friend walks in
        Assert.Null(body.Raise(160, 80, 160));
        Assert.Null(body.Raise(160, 80, 80));       // they leave: not lowered
        Assert.Null(body.Raise(80, 80, 160));       // hit down to its own full health
        Assert.Null(body.Raise(80, 80, 240));
    }

    [Fact]
    public void A_taken_over_void_enemy_keeps_what_its_copy_lost() {
        var hurt = new VoidBody();
        hurt.Watch(80);
        hurt.Watch(160);
        hurt.Watch(80);
        Assert.Null(hurt.Raise(80, 80, 160));
        Assert.Null(new VoidBody().Raise(100, 80, 160)); // come back to, hurt
        var whole = new VoidBody();
        whole.Watch(160);
        Assert.Null(whole.Raise(160, 80, 160));
        Assert.Equal(240, whole.Raise(160, 80, 240));
    }

    [Fact]
    public void Health_and_switch_points_scale_together() {
        Assert.Equal(2000, BossScaling.ScaleHp(1000, 2f));
        Assert.Equal(1000f, BossScaling.ScaleThreshold(500f, 2f));
    }

    [Fact]
    public void Multiplier_never_drops_below_a_tenth() =>
        Assert.Equal(0.1f, BossScaling.Multiplier(2, -500, 0), 3);

    [Fact]
    public void Health_rounds_to_the_nearest_whole_number_and_stays_above_zero() {
        Assert.Equal(371, BossScaling.ScaleHp(247, 1.5f));
        Assert.Equal(1, BossScaling.ScaleHp(3, 0.1f));
    }

}
