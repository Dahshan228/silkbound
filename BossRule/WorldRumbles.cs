using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (Silkbound 0.3.27) A room's world rumbles (the Sands of Karak's heavy wind: WorldRumbleManager's random wait, rumble
/// and sound, its camera shake, the wind regions' and swaying plants' speed, its particles) the same in every game in
/// the room. Each game rolled its own, so one player's screen shook and their wind blew hard while the other's stayed
/// calm. The scene host's game runs each rumble from a seed it sends; a following game plays only the host's, from
/// that seed (the same rumble and sound), and its own loop plays none.
/// </summary>
internal static class WorldRumbles {
    /// <summary>Sends this game's rumble (scene, manager, seed); null while not connected.</summary>
    public static Action<string, string, int>? Send;

    /// <summary>Whether another game runs this room (this game follows its rumbles).</summary>
    public static Func<bool>? Follows;

    private static bool _fromHost;

    private static readonly System.Reflection.MethodInfo DoNewRumble = AccessTools.Method(typeof(WorldRumbleManager), "DoNewRumble");
    private static readonly AccessTools.FieldRef<WorldRumbleManager, bool> Prevented =
        AccessTools.FieldRefAccess<WorldRumbleManager, bool>("isRumblesPrevented");

    public static void Apply(Harmony harmony) {
        harmony.Patch(DoNewRumble, prefix: new HarmonyMethod(typeof(WorldRumbles), nameof(Prefix)),
            postfix: new HarmonyMethod(typeof(WorldRumbles), nameof(Postfix)));
    }

    private static string Room() => GameManager.SilentInstance?.sceneName ?? "";

    public static bool Prefix(WorldRumbleManager __instance, ref float __result, out Random.State? __state) {
        __state = null;
        if (_fromHost) return true;
        if (Follows?.Invoke() == true) {
            // ponytail: the loop asks again in a second; the scene host's word plays the rumble
            __result = 1f;
            return false;
        }

        if (Send == null) return true;
        var seed = Random.Range(int.MinValue, int.MaxValue);
        __state = Random.state;
        Random.InitState(seed);
        Send(Room(), __instance.name, seed);
        return true;
    }

    public static void Postfix(Random.State? __state) {
        if (__state is { } saved) Random.state = saved;
    }

    /// <summary>The scene host's rumble: played here from its seed (unless this game's hero is where none play).</summary>
    public static void Received(string scene, string manager, int seed) {
        if (Follows?.Invoke() != true || scene != Room()) return;
        var target = Object.FindObjectsByType<WorldRumbleManager>(FindObjectsSortMode.None)
            .FirstOrDefault(m => m && m.isActiveAndEnabled && m.name == manager);
        if (target == null || Prevented(target)) return;
        var saved = Random.state;
        Random.InitState(seed);
        _fromHost = true;
        try {
            DoNewRumble.Invoke(target, null);
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] The scene host's world rumble did not play here: {e.GetBaseException().Message}");
        } finally {
            _fromHost = false;
            Random.state = saved;
        }
    }
}
