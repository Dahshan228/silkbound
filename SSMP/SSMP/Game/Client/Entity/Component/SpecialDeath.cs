using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

internal static class SpecialDeath {
    /// <summary>
    /// Whether the copy dies the regular way. A kind whose scripted death the copy follows (kindFollows: the Shellwood
    /// Wasp, marked dead while its native animation runs) keeps the special path; every other kind dies the regular way,
    /// as before 0.3.19: the Widow's scripted death is her end, which runs in the scene host's game only, and following
    /// it took the friend into her memory (NOTES 322).
    /// </summary>
    internal static bool UsesRegularPath(bool markedDead, bool scripted, bool overridden, bool kindFollows) =>
        markedDead && (!(FollowsNativeDeath() && kindFollows) || overridden || !scripted);

    /// <summary>The kinds whose copies follow their scripted death (wasp_death's, NOTES 128).</summary>
    internal static bool KindFollows(EntityType type) => type == EntityType.WoodWasp;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FollowsNativeDeath() => true;

    /// <summary>
    /// (0.3.52) Whether an enemy at no health that was told to die did not: its script gave it health back (the Bay
    /// Pirate Boss refuses his first death), or it fights on a second later. The game tells it again at each hit that
    /// lands; another player's hits did only as its health went below 1, so nobody but the scene host could end him. Not
    /// at once: that player's next hit, landed before its game heard of the death, would start it over.
    /// </summary>
    internal static bool Refused(int hp, int hpAtDeath, float sinceDeath) => hp > hpAtDeath || sinceDeath > 1f;
}
