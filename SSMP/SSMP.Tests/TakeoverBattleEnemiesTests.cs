using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class TakeoverBattleEnemiesTests {
    [Theory]
    [InlineData(true, true, false, false, false, true)]
    [InlineData(true, false, true, false, false, true)]
    [InlineData(true, false, false, true, false, true)]
    [InlineData(true, false, false, false, true, true)]
    [InlineData(true, false, false, false, false, false)]
    [InlineData(false, true, true, true, true, false)]
    public void Only_dead_originals_inside_a_battle_wave_are_retired(
        bool inBattleWave,
        bool copyKeptDead,
        bool copyDead,
        bool copyMissing,
        bool copyDiedByHp,
        bool retire) =>
        Assert.Equal(retire, TakeoverBattleEnemies.RetiresWaveOriginal(
            inBattleWave, copyKeptDead, copyDead, copyMissing, copyDiedByHp));
}
