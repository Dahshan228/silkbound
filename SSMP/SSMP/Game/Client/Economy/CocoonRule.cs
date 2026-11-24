namespace SSMP.Game.Client.Economy;

/// <summary>
/// (Silkbound 0.3.24, shared economy) The group's cocoon. A death moves the shared wallet into it as the game alone does
/// (a Dead Purse keeps its share in the wallet), but a cocoon not yet broken keeps its money: in the game alone a second
/// death loses the first cocoon's, and in co-op two players often go down moments apart (the spec's call).
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class CocoonRule {
    /// <summary>The cocoon's money and the wallet after a death.</summary>
    /// <param name="keepShare">The Dead Purse's share (Gameplay.DeadPurseHoldPercent).</param>
    public static (int Pool, int Wallet) PoolAfterDeath(int oldPool, int wallet, bool deadPurse, float keepShare) {
        // as HeroController.Die: Mathf.RoundToInt(geo * DeadPurseHoldPercent)
        var keep = deadPurse ? (int) System.Math.Round(wallet * keepShare) : 0;
        return (oldPool + wallet - keep, keep);
    }

    /// <summary>Whether a step of the game's death moved the money (its lethal block ran): the pool or the wallet changed.</summary>
    public static bool DeathRan(int poolBefore, int poolAfter, int walletBefore, int walletAfter) =>
        poolBefore != poolAfter || walletBefore != walletAfter;
}
