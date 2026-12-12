using System.Linq;

namespace BossRule;

/// <summary>(Silkbound 0.3.40) <see cref="RandomChildren"/>'s picks as told between the games. Unity-free, so it is tested
/// without the game.</summary>
internal static class RandomPicks {
    /// <summary>The children turned on since the last look, as "i,j" (a child the last look never saw was off).</summary>
    public static string TurnedOn(bool[] before, bool[] now) =>
        string.Join(",", Enumerable.Range(0, now.Length).Where(i => now[i] && !(i < before.Length && before[i])));

    /// <summary>The told children this game's timer has.</summary>
    public static int[] Indices(string told, int count) =>
        told.Split(',').Select(s => int.TryParse(s, out var i) ? i : -1).Where(i => i >= 0 && i < count).ToArray();
}
