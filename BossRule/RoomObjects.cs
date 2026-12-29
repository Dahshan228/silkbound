using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (0.3.52, issue #21) The room's objects of a kind without a search of the room. Every search goes through all of it (1 to
/// 7 ms), and a dozen of them once a second, most in the same frame, stuttered in every room at a good frame rate. Each
/// kind asked for here signs in as it comes out (BossRulePlugin patches its Awake or OnEnable), so an object the story
/// brings out later is there at once too.
/// </summary>
internal static class RoomObjects {
    private static readonly Dictionary<Type, HashSet<Component>> Kinds = new();
    private static PlayMakerFSM[] _fsms = [];
    private static bool _fsmCame = true;

    /// <summary>Postfix on what each kind runs as it comes out.</summary>
    public static void Came(Component __instance) {
        if (!Kinds.TryGetValue(__instance.GetType(), out var kind)) Kinds[__instance.GetType()] = kind = [];
        kind.Add(__instance);
    }

    /// <summary>Those out now, as FindObjectsByType gives them (their object on, the component on or off).</summary>
    public static T[] Of<T>() where T : Component {
        if (!Kinds.TryGetValue(typeof(T), out var kind)) return [];
        kind.RemoveWhere(c => !c);
        return kind.Where(c => c.gameObject.activeInHierarchy).Cast<T>().ToArray();
    }

    /// <summary>Postfix on PlayMakerFSM.Awake: one more to find, a new room's or an enemy's copy.</summary>
    public static void FsmCame() => _fsmCame = true;

    /// <summary>The state machines that are on, of this name, from the game's own list.</summary>
    public static IEnumerable<PlayMakerFSM> FsmsOn(string fsm) => PlayMakerFSM.FsmList.Where(f => f && f.FsmName == fsm);

    /// <summary>Every state machine of the room, off ones too: searched for only once another came since the last time.</summary>
    public static IEnumerable<PlayMakerFSM> AllFsms() {
        if (_fsmCame) {
            _fsmCame = false;
            _fsms = Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        return _fsms.Where(f => f);
    }
}
