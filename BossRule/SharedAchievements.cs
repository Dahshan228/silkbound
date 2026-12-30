using System;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.53) The game awards an achievement in the game that does the deed only, and never looks back: a friend missed
/// those of the group's masks, spools, quests and maps that someone else finished (Nexus, 2026-12-29). Each one goes to
/// every connected player's game now, which awards it as its own (AwardAchievementToPlayer: only one it knows, and once).
/// </summary>
internal static class SharedAchievements {
    /// <summary>Tells the other players (set by the client add-on).</summary>
    public static Action<string>? Send;

    /// <summary>True while this game awards one another game sent: that one is not sent on.</summary>
    private static bool _applyingReceived;

    /// <summary>Harmony prefix on AwardAchievementToPlayer, and on QueueAchievement: one that waits for the next room
    /// would come too late if its player quits before it (the connection ends first). Also one this player has already,
    /// as the others may not.</summary>
    public static void AwardPrefix(string key) {
        if (_applyingReceived || Send == null || string.IsNullOrEmpty(key)) return;
        Debug.Log($"[BossRule] Achievement {key} shared");
        Send(key);
    }

    /// <summary>Harmony prefix on QueueAchievementProgress (all masks, all spools): a full count is awarded with the queue.</summary>
    public static void ProgressPrefix(string key, int value, int max) {
        if (value >= max) AwardPrefix(key);
    }

    /// <summary>Another player's game awarded it.</summary>
    public static void Received(AchievementEarned earned) {
        if (GameManager.SilentInstance is not { } gm || gm.achievementHandler == null) return;
        Debug.Log($"[BossRule] Achievement {earned.Key} earned by another player");
        _applyingReceived = true;
        try {
            gm.AwardAchievement(earned.Key);
        } finally {
            _applyingReceived = false;
        }
    }
}
