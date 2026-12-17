using System;

namespace BossRule;

/// <summary>
/// (Silkbound, remote fishing) When another player's lure shows in this game, its line's bend, and how it follows its
/// place (<see cref="LureShare"/>). No Unity here: the tests compile it.
/// </summary>
internal static class LureRule {
    /// <summary>How often the fisher's game sends its lure's place, in seconds.</summary>
    public const float SendEvery = 1f / 15f;

    /// <summary>How long a lure stays after its fisher's last word, in seconds: a Blue Angel start that comes after the
    /// lure went (the boss yanks it) still finds it.</summary>
    public const float KeepAfterOut = 0.5f;

    /// <summary>A stream quiet this long, in seconds, has lost its last word: the lure goes.</summary>
    public const float Silence = 1f;

    /// <summary>The share of the gap a stand-in closes per second (times the frame's time).</summary>
    public const float Speed = 20f;

    /// <summary>A stand-in further than this from its place jumps there (a cast's first place, a lost stretch).</summary>
    public const float Snap = 3f;

    /// <summary>A loose line hangs this share of its length below the straight line.</summary>
    public const float Sag = 0.15f;

    /// <summary>Whether a remote lure shows: out and heard within <see cref="Silence"/>, or ended less than
    /// <see cref="KeepAfterOut"/> ago.</summary>
    public static bool Shows(bool @out, float sinceOutEnded, float sinceHeard) =>
        @out ? sinceHeard < Silence : sinceOutEnded < KeepAfterOut;

    /// <summary>The line's two middle points, at a third and two thirds of the way, hanging by <see cref="Sag"/> of
    /// its length while the fish is not hooked (a hooked line pulls straight).</summary>
    public static (float X1, float Y1, float X2, float Y2) MidPoints(float sx, float sy, float ex, float ey, bool hooked) {
        var dx = ex - sx;
        var dy = ey - sy;
        var sag = hooked ? 0f : (float) Math.Sqrt(dx * dx + dy * dy) * Sag;
        return (sx + dx / 3f, sy + dy / 3f - sag, sx + dx * 2f / 3f, sy + dy * 2f / 3f - sag);
    }

    /// <summary>A stand-in's next place on the way to its latest one.</summary>
    public static (float X, float Y) Toward(float x, float y, float tx, float ty, float dt) {
        var dx = tx - x;
        var dy = ty - y;
        if (dx * dx + dy * dy > Snap * Snap) return (tx, ty);
        var step = Math.Min(1f, Speed * dt);
        return (x + dx * step, y + dy * step);
    }
}
