using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (Silkbound 0.3.40) A room's random child timers (ActivateRandomChildrenTimer: the Town Assault's cannon barrage, its
/// cannonballs landing in the sea and on the stones of Bay_01) the same in every game in the room. Each game rolled its
/// own picks and times, so the two players saw different impacts and splashes behind them (user, watching both). The
/// scene host's game tells which children its timers turned on; a following game's timer rolls none (its routine never
/// runs) and turns on the scene host's.
/// </summary>
internal static class RandomChildren {
    /// <summary>Sends this game's turned-on children (scene, timer path, child indices "3,17"); null while not connected.</summary>
    public static Action<string, string, string>? Send;

    /// <summary>Whether another game runs this room (this game shows its timers' picks).</summary>
    public static Func<bool>? Follows;

    private static string? _scene;
    private static float _nextFind;
    private static ActivateRandomChildrenTimer[] _timers = [];
    private static readonly Dictionary<ActivateRandomChildrenTimer, bool[]> LastLook = new();
    // the timers whose roll this game held while it followed: rolled again once it runs the room (the scene host left)
    private static readonly HashSet<ActivateRandomChildrenTimer> Held = new();

    /// <summary>Prefix on the timer's <c>Routine</c>: a following game's timer never rolls.</summary>
    public static bool RoutinePrefix(ActivateRandomChildrenTimer __instance, ref IEnumerator __result) {
        if (Follows?.Invoke() != true) return true;
        Held.Add(__instance);
        __result = Enumerable.Empty<object>().GetEnumerator();
        return false;
    }

    /// <summary>Every frame (connected): the scene host's game tells the children its timers turned on.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            _nextFind = 0f;
            LastLook.Clear();
            Held.Clear();
        }

        if (scene == null || Follows?.Invoke() is not { } follows) return;
        if (Time.unscaledTime >= _nextFind) {
            _nextFind = Time.unscaledTime + 1f;
            _timers = Object.FindObjectsByType<ActivateRandomChildrenTimer>(FindObjectsSortMode.None);
            // a timer that started before this game knew its part in the room (a joiner's own roll at the room's load), or
            // held while it followed (the scene host left): started again (its children off, as its start does), its roll
            // now this game's part's (RoutinePrefix)
            foreach (var timer in _timers) {
                if (timer == null || !timer.isActiveAndEnabled || Held.Contains(timer) == follows) continue;
                Held.Remove(timer);
                timer.enabled = false;
                timer.enabled = true;
            }
        }

        if (follows || Send == null) return;
        foreach (var timer in _timers) {
            if (timer == null || !timer.isActiveAndEnabled) continue;
            var t = timer.transform;
            var now = new bool[t.childCount];
            for (var i = 0; i < now.Length; i++) now[i] = t.GetChild(i).gameObject.activeSelf;
            var told = LastLook.TryGetValue(timer, out var before) ? RandomPicks.TurnedOn(before, now) : "";
            LastLook[timer] = now;
            if (told != "") Send(scene, PathOf(t), told);
        }
    }

    /// <summary>The scene host's timer turned these children on: this game's turns on the same (again, if still on).</summary>
    public static void Received(string scene, string path, string told) {
        if (Follows?.Invoke() != true || scene != GameManager.SilentInstance?.sceneName) return;
        var timer = Object.FindObjectsByType<ActivateRandomChildrenTimer>(FindObjectsSortMode.None)
            .FirstOrDefault(x => PathOf(x.transform) == path);
        if (timer == null || !timer.isActiveAndEnabled) return;
        foreach (var i in RandomPicks.Indices(told, timer.transform.childCount)) {
            var child = timer.transform.GetChild(i).gameObject;
            if (child.activeSelf) child.SetActive(false);  // still on from its last impact here: this one plays from its start
            child.SetActive(true);
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
