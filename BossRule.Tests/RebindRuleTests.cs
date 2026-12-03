using Xunit;

namespace BossRule.Tests;

public class RebindRuleTests {
    [Fact]
    public void A_death_with_a_friend_up_goes_down() => Assert.True(RebindRule.MayGoDown(true, false, true, 0, 1));

    [Fact]
    public void No_down_when_off_non_lethal_alone_or_used_up() {
        Assert.False(RebindRule.MayGoDown(false, false, true, 0, 1));
        Assert.False(RebindRule.MayGoDown(true, true, true, 0, 1));
        Assert.False(RebindRule.MayGoDown(true, false, false, 0, 1));
        Assert.False(RebindRule.MayGoDown(true, false, true, 1, 1));
    }

    [Fact]
    public void Two_rescues_per_fight_allow_a_second_down() => Assert.True(RebindRule.MayGoDown(true, false, true, 1, 2));

    [Fact]
    public void At_the_cocoon_within_one_and_a_half_units() {
        Assert.True(RebindRule.AtCocoon(1f, 1f));
        Assert.False(RebindRule.AtCocoon(1.2f, 1.2f));
    }
}
