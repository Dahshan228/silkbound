using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SSMP.Api.Client;
using SSMP.Game.Client.Entity.Component;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.51) Act 3's ordinary void enemies grow with the players in the room, and with how far their needles are upgraded
/// (<see cref="BossScaling.VoidMultiplier"/>): the void doubles a health meant for one player, so a pair with upgraded
/// needles killed most of them in two or three hits. The game that runs the enemy raises it while it is unhurt; SSMP's
/// health sync gives the others the new health. Listed bosses are <see cref="StartGate"/>'s.
/// </summary>
internal static class VoidHealth {
    private const float LookEvery = 0.25f;

    private static readonly AccessTools.FieldRef<HealthManager, int> OwnHealth = AccessTools.FieldRefAccess<HealthManager, int>("initHp");
    private static readonly ConditionalWeakTable<HealthManager, VoidBody> Bodies = new();
    private static float _nextLook;

    public static IClientManager? Client;

    /// <summary>Each frame while connected; looks every <see cref="LookEvery"/> s.</summary>
    public static void Tick(IReadOnlyList<BossEntry> bosses) {
        if (Client is not { } client || Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + LookEvery;
        if (GameManager.SilentInstance?.sceneName is not { } scene || PlayerData.instance is not { } own) return;

        var needles = client.Players.Where(p => p.IsInLocalScene).Select(p => PlayerList.NeedleOf(p.Id) ?? own.nailUpgrades)
            .Append(own.nailUpgrades).ToList();
        var multiplier = BossScaling.VoidMultiplier(needles.Count, client.ServerSettings.BossHealthPerPlayer, (float) needles.Average());
        var listed = bosses.Where(e => e.Scene == scene).SelectMany(e => e.Boss.Split('|')).ToList();
        foreach (var (enemy, copy, runsHere) in HealthManagerComponent.Enemies) {
            if (enemy == null) continue;
            var body = Bodies.GetOrCreateValue(enemy);
            if (!runsHere) {
                if (copy != null) body.Watch(copy.hp);
                continue;
            }

            if (!IsVoid(enemy, scene) || enemy.SendDamageTo != null || listed.Contains(enemy.gameObject.name)) continue;
            var full = Mathf.FloorToInt(OwnHealth(enemy) * StartGate.VoidHealth(enemy));
            if (full <= 0 || body.Raise(enemy.hp, full, BossScaling.ScaleHp(full, multiplier)) is not { } hp) continue;
            Debug.Log($"[BossRule] {enemy.name}: void health {enemy.hp} -> {hp} for {needles.Count} players");
            enemy.hp = hp;
        }
    }

    /// <summary>Taken by the void (the game doubled its health), or at home in it.</summary>
    private static bool IsVoid(HealthManager enemy, string scene) => scene.StartsWith("Abyss_", StringComparison.Ordinal) ||
        enemy.TryGetComponent<BlackThreadState>(out var state) && state.IsBlackThreaded;
}
