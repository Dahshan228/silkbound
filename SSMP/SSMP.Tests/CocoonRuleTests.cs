using SSMP.Game.Client.Economy;
using Xunit;

namespace SSMP.Tests;

// (Silkbound 0.3.24, shared economy) a death puts the shared wallet into the group's cocoon, as the game alone puts the
// player's; a second death before the cocoon is broken keeps the first's money in it
public class CocoonRuleTests {
    [Fact]
    public void A_death_moves_the_wallet_into_the_cocoon() =>
        Assert.Equal((120, 0), CocoonRule.PoolAfterDeath(oldPool: 0, wallet: 120, deadPurse: false, keepShare: 0.5f));

    [Fact]
    public void The_dead_purse_keeps_its_share() =>
        Assert.Equal((90, 30), CocoonRule.PoolAfterDeath(oldPool: 0, wallet: 120, deadPurse: true, keepShare: 0.25f));

    [Fact]
    public void A_second_death_keeps_the_first_cocoons_money() =>
        Assert.Equal((170, 0), CocoonRule.PoolAfterDeath(oldPool: 120, wallet: 50, deadPurse: false, keepShare: 0.5f));

    // the game's own step: an unchanged pool and wallet mean its death block did not run (a non-lethal death)
    [Fact]
    public void Only_a_step_that_moved_the_money_was_a_death() {
        Assert.True(CocoonRule.DeathRan(poolBefore: 120, poolAfter: 0, walletBefore: 0, walletAfter: 0));
        Assert.True(CocoonRule.DeathRan(poolBefore: 0, poolAfter: 50, walletBefore: 50, walletAfter: 0));
        Assert.False(CocoonRule.DeathRan(poolBefore: 0, poolAfter: 0, walletBefore: 0, walletAfter: 0));
        Assert.False(CocoonRule.DeathRan(poolBefore: 70, poolAfter: 70, walletBefore: 40, walletAfter: 40));
    }
}
