using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) How a downed player's cocoon looks in each game: shown where they went down (following their hero, or
/// their Hornet's copy), its window running out in its own look. Keyed by player id; <see cref="Self"/> is this game's
/// own player.
/// </summary>
internal static class RebindLook {
    /// <summary>The key of this game's own player's cocoon (SSMP's client API has no local player id).</summary>
    public const ushort Self = ushort.MaxValue;

    public static void Show(ushort player, Transform follow, float window) { }

    public static void Hide(ushort player) { }

    /// <summary>Once per frame: each cocoon's window look.</summary>
    public static void Tick() { }

    /// <summary>Every cocoon gone (the connection ended).</summary>
    public static void Clear() { }
}
