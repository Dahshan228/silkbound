namespace BossRule;

/// <summary>(Silkbound) Rebind's choices that need no game: whether a death becomes a down, whether a Bind is at a cocoon.</summary>
internal static class RebindRule {
    /// <summary>
    /// A death becomes a down when Rebind is on, the death is lethal, a friend in the room is up (not downed, not
    /// watching) and this player has not used up their rescues in this fight or room visit.
    /// </summary>
    public static bool MayGoDown(bool enabled, bool nonLethal, bool friendUp, int usedHere, int perFight) =>
        enabled && !nonLethal && friendUp && usedHere < perFight;

    /// <summary>A rescuer this far from a downed friend's Hornet is touching their cocoon.</summary>
    public static bool AtCocoon(float dx, float dy) => dx * dx + dy * dy <= 1.5f * 1.5f;
}
