namespace SSMP.Game.Client.Entity;

/// <summary>
/// (Silkbound) When a grab enemy goes to the player it picks and when it comes back (the grab checks read only the
/// local hero, so only the picked player's game can grab them): docs/superpowers/specs/2026-12-04-grab-handover-design.md.
/// </summary>
internal static class GrabHandover {
    /// <summary>Seconds the enemy picks another player before it goes to them.</summary>
    public const float HandOverAfter = 0.5f;

    /// <summary>Seconds the enemy picks someone else before it comes back to the scene host.</summary>
    public const float HandBackAfter = 2f;

    /// <summary>Seconds after a player handed the enemy back before it may go to them again.</summary>
    public const float PingPongGuard = 1.5f;

    /// <summary>(0.3.52) How near a player is to what catches them (a tendril) as they reach for it.</summary>
    public const float Reach = 1.5f;

    /// <summary>(0.3.52) Seconds a touch of it in a game that did not run the enemy still counts once it does.</summary>
    public const float TouchCounts = 0.6f;

    /// <summary>
    /// (0.3.52) Whether it changes hands at once, without the wait: the other player reaches for what catches them and
    /// this game's does not. A jump into a tendril that hangs overhead is over sooner than <see cref="HandOverAfter"/>.
    /// </summary>
    public static bool AtOnce(float theirDistance, float ownDistance, bool heroHeld) =>
        !heroHeld && theirDistance <= Reach && ownDistance > Reach;

    /// <summary>Seconds between two looks at the grab enemies.</summary>
    public const float CheckEvery = 0.1f;

    /// <summary>Whether an FSM action is a grab check: the game's grabs ask the local hero through one of these.</summary>
    public static bool IsGrabCheck(string actionType, string? behaviour, string? method) =>
        actionType == "CanHeroBeGrabbed" ||
        actionType == "CallMethodProper" && behaviour == "HeroController" &&
        method is "CanBeBarnacleGrabbed" or "TakeChompDamage";

    /// <summary>The scene host hands it to the player it picks, never while its own hero is held (mid-grab).</summary>
    public static bool HandsOver(float pickedFor, float sinceTheyHandedBack, bool heroHeld) =>
        !heroHeld && pickedFor >= HandOverAfter && sinceTheyHandedBack >= PingPongGuard;

    public static bool HandsBack(float notPickedFor, bool heroHeld) => notPickedFor >= HandBackAfter && !heroHeld;

    /// <summary>
    /// Whether a takeover starts the enemy afresh: its runner left while its hero was held (died, quit), so its last
    /// state is a grab, and entering it would run that grab on the taking game's own hero.
    /// </summary>
    public static bool StartsOver(bool grabCapable, bool runnerHeld) => grabCapable && runnerHeld;

    /// <summary>
    /// Whether it is done with: dead, or its hp spent (a barnacle dies by its FSM, its health manager never says dead).
    /// Never handed again.
    /// </summary>
    public static bool Done(bool dead, int hp) => dead || hp <= 0;

    /// <summary>
    /// (0.3.49) Whether its own script ended it, its health not spent: a Gloomfly its captive struggles out of. No Die ran,
    /// so no death went out, and it stayed in the other game, to be handed on from there as a fly that hangs still.
    /// </summary>
    public static bool DiedByScript(bool dead, int hp) => dead && hp > 0;

    /// <summary>
    /// What a runner says of its hero for <see cref="StartsOver"/>: held when its control is taken. Leaving (a door or
    /// warp also takes control, and is no grab) or dying says nothing new (null), so the word before stands: one who
    /// leaves or dies held is still held. A spent or hidden enemy (<paramref name="enemyGone"/>) holds no one.
    /// </summary>
    public static bool? HeldWord(bool controlTaken, bool leaving, bool dead, bool enemyGone) =>
        leaving || dead ? null : controlTaken && !enemyGone;
}
