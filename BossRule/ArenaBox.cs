using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>(0.3.46) An arena's inside, by its room's own objects. Unity-free.</summary>
internal readonly record struct ArenaBox(float Left, float Right, float Bottom, float Top) {
    /// <summary>How far from a gate's middle a hero is clear of it as it shuts.</summary>
    public const float ClearOfGate = 2f;

    /// <summary>Gates this near the middle of an arena with no trigger are its floor's or roof's, not its sides'.</summary>
    private const float Middle = 8f;

    /// <summary>A camera lock's area starts as high as its hero's feet (Cog_10_Destroyed's 0.6 above them): this lower.</summary>
    private const float Floor = 4f;

    public bool Holds(float x, float y) => x >= Left && x <= Right && y >= Bottom && y <= Top;

    /// <summary>
    /// The start trigger's and the camera locks' areas together, cut off at the nearest gate on each side of the
    /// trigger: a camera lock reaches past the gates of many arenas (Greymoor_04's by 15), where a friend is shut out.
    /// With neither area, the side of its gates its enemies are on (<see cref="Beside"/>).
    /// </summary>
    public static ArenaBox? Inside(IReadOnlyCollection<ArenaBox> trigger, IReadOnlyCollection<ArenaBox> locks, IEnumerable<float> gates) {
        if (trigger.Count + locks.Count == 0) return null;
        var all = Around(trigger.Concat(locks.Select(l => l with { Bottom = l.Bottom - Floor })));
        float from, to;
        if (trigger.Count > 0) {
            var t = Around(trigger);
            (from, to) = (t.Left, t.Right);
        } else {
            var middle = (all.Left + all.Right) / 2;
            (from, to) = (middle - Middle, middle + Middle);
        }

        foreach (var gate in gates) {
            if (gate < from) all = all with { Left = Math.Max(all.Left, Math.Min(from, gate + ClearOfGate)) };
            else if (gate > to) all = all with { Right = Math.Min(all.Right, Math.Max(to, gate - ClearOfGate)) };
        }

        return all;
    }

    /// <summary>
    /// The inside of an arena that has gates but names no area (Bone_Steel_Servant, Dust_03, Bone_East_25; read as the
    /// whole room, it shut a friend at the far door out): from the nearest gate on each side of its enemies. Null with no
    /// gate or no enemy: the whole room.
    /// </summary>
    public static ArenaBox? Beside(IReadOnlyCollection<float> enemies, IReadOnlyCollection<float> gates) {
        if (enemies.Count == 0 || gates.Count == 0) return null;
        var (from, to) = (enemies.Min(), enemies.Max());
        return new ArenaBox(
            gates.Where(g => g < from).Select(g => Math.Min(from, g + ClearOfGate)).DefaultIfEmpty(float.MinValue).Max(),
            gates.Where(g => g > to).Select(g => Math.Max(to, g - ClearOfGate)).DefaultIfEmpty(float.MaxValue).Min(),
            float.MinValue, float.MaxValue);
    }

    private static ArenaBox Around(IEnumerable<ArenaBox> boxes) => boxes.Aggregate((a, b) => new ArenaBox(
        Math.Min(a.Left, b.Left), Math.Max(a.Right, b.Right), Math.Min(a.Bottom, b.Bottom), Math.Max(a.Top, b.Top)));
}
