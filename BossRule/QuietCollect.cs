using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.52) The game stops for some 80 ms to collect its garbage once it has used its heap up. It does so behind a room
/// change where it can; playing together uses the heap up sooner, in the middle of a fight in one room. So it is done early,
/// in a moment nobody plays through: on a bench, paused, dead, in a cutscene.
/// </summary>
internal static class QuietCollect {
    private const float Every = 0.5f;
    private static float _nextLook, _last = float.NegativeInfinity;

    /// <summary>Once per frame while connected.</summary>
    public static void Tick() {
        var now = Time.unscaledTime;
        if (now < _nextLook) return;
        _nextLook = now + Every;
        if (!Quiet() || !Due(GCManager.GetMonoHeapUsage() / 1048576.0, GCManager.HeapUsageThreshold, now - _last)) return;
        _last = now;
        GCManager.Collect();
    }

    /// <summary>Whether it pays: over half of what the game allows is used, and it was not just done.</summary>
    internal static bool Due(double usedMb, double allowedMb, float sinceLast) => usedMb > allowedMb / 2 && sinceLast > 20f;

    private static bool Quiet() => GameManager.SilentInstance is { } gm && HeroController.SilentInstance is { } hero &&
        (gm.GameState is GlobalEnums.GameState.PAUSED or GlobalEnums.GameState.CUTSCENE || hero.cState.dead ||
         PlayerData.instance is { atBench: true });
}
