namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop) At a scene-host takeover (<see cref="Entity.MakeHost"/>), a wave enemy that died while following another game
/// only ran death on its client copy, leaving its original inactive inside its <c>BattleWave</c>. Retiring that
/// original lets <c>BattleScene</c>'s child counts and subsequent waves see only enemies still alive.
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class TakeoverBattleEnemies {
    /// <summary>
    /// Whether a <c>BattleWave</c>'s original enemy should be retired (marked dead, disabled, and detached from the
    /// wave) at a scene-host takeover instead of staying inside the wave.
    /// </summary>
    public static bool RetiresWaveOriginal(
        bool inBattleWave,
        bool copyKeptDead,
        bool copyDead,
        bool copyMissing,
        bool copyDiedByHp) =>
        inBattleWave && (copyKeptDead || copyDead || copyMissing || copyDiedByHp);
}
