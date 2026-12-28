using System;

namespace BossRule;

/// <summary>
/// Boss health from the host's boss settings: more for each extra player at the fight's start, or a fixed percent.
/// Phase switch points scale with the health, so phases come at the same share of it. Unity-free.
/// </summary>
internal static class BossScaling {
    /// <summary>
    /// <c>fixedPercent / 100</c> when it is above 0, otherwise <c>1 + perPlayerPercent / 100 * (players - 1)</c>;
    /// never below a tenth.
    /// </summary>
    public static float Multiplier(int playersAtStart, int perPlayerPercent, int fixedPercent) {
        var multiplier = fixedPercent > 0
            ? fixedPercent / 100f
            : 1f + perPlayerPercent / 100f * Math.Max(playersAtStart - 1, 0);   // (nobody counted in: no less than alone)
        return Math.Max(multiplier, 0.1f);
    }

    /// <summary>
    /// A void enemy's: the same share for each extra player, up to twice as much as their needles are upgraded (none 1x,
    /// all four 2x: at the default 50% a fully upgraded pair needs as many hits each as one of them alone).
    /// </summary>
    public static float VoidMultiplier(int players, int perPlayerPercent, float averageUpgrades) =>
        1f + perPlayerPercent / 100f * Math.Max(players - 1, 0) * (1f + Math.Min(Math.Max(averageUpgrades, 0f), 4f) / 4f);

    /// <summary>
    /// The base health times the multiplier, to the nearest whole number, at least 1.
    /// </summary>
    public static int ScaleHp(int baseHp, float multiplier) =>
        Math.Max(1, (int) Math.Round(baseHp * multiplier, MidpointRounding.AwayFromZero));

    public static float ScaleThreshold(float value, float multiplier) => value * multiplier;
}
