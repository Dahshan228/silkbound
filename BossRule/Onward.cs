using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// What of an arena a held fight shuts: the catalog's onward objects named for the door this game's hero came in by
/// (round three's walk-past sweep found each one open while the fight waited, as only the fight's start shuts it).
/// The way in is never among them, so nobody is shut outside (spec section 3, rule 2), in the second player's game
/// either; without a known door nothing is shut. Unity-free.
/// </summary>
internal static class Onward {
    public static IReadOnlyList<string> Shut(IReadOnlyList<BossOnward> onward, string? entryGate) =>
        entryGate == null ? [] : onward.Where(o => o.From.Contains(entryGate)).Select(o => o.Object).ToList();

    /// <summary>
    /// (0.3.49) The gates an ordinary arena shuts while it waits, by their place in the list: all but the way in, which is
    /// the last gate this game's hero went by, with those beside it (Dock_03c has two above each other, Bone_18 two behind each other). By the
    /// hero's own path: Slab_23's start is right by its far gate. One who went by none came in where the arena has no
    /// gate, and leaves there.
    /// </summary>
    public static IReadOnlyList<int> Ahead(IReadOnlyList<(float X, float Y)> gates, IReadOnlyList<(float X, float Y)> path) {
        static bool Near((float X, float Y) a, (float X, float Y) b, float x, float y) => Math.Abs(a.X - b.X) <= x && Math.Abs(a.Y - b.Y) <= y;
        var all = Enumerable.Range(0, gates.Count);
        for (var i = path.Count - 1; i >= 0; i--) {
            var at = path[i];
            var by = all.Where(g => Near(gates[g], at, 4f, 8f)).ToList();
            if (by.Count > 0) return all.Where(g => !by.Any(w => Near(gates[g], gates[w], 8f, 12f))).ToList();
        }

        return all.ToList();
    }
}
