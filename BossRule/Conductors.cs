using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (Silkbound) A fight's conductor (bosses.json "conductor"): a room FSM that is no enemy of its own and picks the boss's
/// moves, as the Clover and Cogwork Dancers' Dancer Control picks where each dancer goes and which dive pattern fires.
/// SSMP shares enemies, not such FSMs, so each game ran its own and picked its own: a friend saw the host's dancers dive
/// while its own game fired no charges, and charges came with no dive. The scene host's conductor runs; each state it
/// enters goes to the room's other games with the seed its random picks drew from (Unity's Random, seeded for that
/// state's enter). There the conductor takes no step of its own (its transitions are dropped) and enters each told state
/// under the same seed, so it picks the same. A game that becomes the scene host enters its conductor's state again, so
/// its own waits and steps run on from there.
/// </summary>
internal static class Conductors {
    /// <summary>Sends that this room's conductor (by name) entered a state, with its seed; null while not connected.</summary>
    public static Action<string, string, string, ushort>? Send;

    /// <summary>Whether this game leads: it runs the room (SSMP's scene host) or is not connected.</summary>
    public static Func<bool>? SceneHost;

    /// <summary>The prefix of a conductor's name in a CutsceneState message (the cutscenes' own names never have it).</summary>
    public const string Prefix = "conduct:";

    private static string? _scene;
    private static float _nextFind;
    private static readonly List<(string Name, string Object, string Fsm)> Wanted = new();
    private static readonly Dictionary<Fsm, string> Watched = new();  // this room's conductors found, by name
    private static readonly HashSet<Fsm> Following = new();  // told a state by the scene host's game: no steps of their own
    private static readonly HashSet<Fsm> Held = new();  // a following conductor's own step held back
    private static readonly HashSet<Fsm> Stepped = new();  // held a step since its last told state: it is due one
    private static readonly AccessTools.FieldRef<Fsm, FsmState?> SwitchTo = AccessTools.FieldRefAccess<Fsm, FsmState?>("switchToState");
    private static bool _telling;  // a told state being entered here
    private static ushort _toldSeed;

    private static bool Hosts => SceneHost?.Invoke() ?? true;

    /// <summary>The name a conductor goes by in messages: its object and FSM.</summary>
    public static string NameOf(string conductor) => Prefix + conductor;

    /// <summary>Once per frame: this room's conductors looked for until found; a new scene host's run on their own.</summary>
    public static void Tick(IReadOnlyList<BossEntry> bosses) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            Stop();
            _scene = scene;
            // several in one fight split by ';' (the Wisp Pyre's four brazier arms, each with an FSM of its own)
            foreach (var conductor in bosses.Where(b => b.Scene == scene && b.Conductor != null)
                         .SelectMany(b => b.Conductor!.Split(';')).Distinct()) {
                var parts = conductor.Split('|');
                if (parts.Length == 2) Wanted.Add((NameOf(conductor), parts[0], parts[1]));
            }
        }

        if (Wanted.Count == 0) return;
        // the room loaded again under the same name (a warp or a respawn into it): the old conductors are gone
        if (Watched.Keys.Any(f => f.Owner == null)) {
            Watched.Clear();
            Following.Clear();
            Held.Clear();
            Stepped.Clear();
        }
        if (Hosts && Following.Count > 0) {
            // this game runs the room now (or plays alone): its conductors go on from where the scene host's left them
            // (a state whose own step was held is entered again, so its waits and picks step on; else its waits run on)
            foreach (var fsm in Following.ToList()) {
                Following.Remove(fsm);
                var again = Stepped.Remove(fsm) && fsm.ActiveState != null;
                if (again) Enter(fsm, fsm.ActiveState!.Name, null);
                Debug.Log($"[BossRule] The conductor {Watched[fsm]} runs here now, from {fsm.ActiveStateName}" +
                          (again ? " (entered again)" : ""));
            }
        }

        var shown = Watched.Keys.All(f => f.Owner is { gameObject.activeInHierarchy: true });
        if ((Watched.Count == Wanted.Count && shown) || Time.unscaledTime < _nextFind) return;
        _nextFind = Time.unscaledTime + 0.5f;
        var fsms = UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var want in Wanted) {
            // the shown one of its name: a part of an enemy is in the scene host's original and in the other games'
            // copy, and the hidden one of the two takes no part (it changes at a takeover)
            var found = fsms.Where(f => f.gameObject.name == want.Object && f.FsmName == want.Fsm)
                .OrderBy(f => f.gameObject.activeInHierarchy ? 0 : 1).FirstOrDefault();
            var was = Watched.FirstOrDefault(w => w.Value == want.Name).Key;
            if (found == null || found.Fsm == was ||
                (was != null && !found.gameObject.activeInHierarchy)) continue;
            if (was != null) {
                Watched.Remove(was);
                Following.Remove(was);
                Held.Remove(was);
                Stepped.Remove(was);
            }
            Watched[found.Fsm] = want.Name;
            Debug.Log($"[BossRule] The conductor {want.Name} is watched ({found.ActiveStateName})");
        }
    }

    /// <summary>The room changed or the connection ended: nothing is watched or followed.</summary>
    public static void Stop() {
        Wanted.Clear();
        Watched.Clear();
        Following.Clear();
        Held.Clear();
        Stepped.Clear();
        _scene = null;
    }

    /// <summary>
    /// Another game in this room said its conductor entered a state under a seed: this game's enters it too and takes no
    /// step of its own from now on. False for a message that is no conductor's (a cutscene's).
    /// </summary>
    public static bool Received(string scene, string name, string state, ushort seed) {
        if (!name.StartsWith(Prefix)) return false;
        if (scene != _scene || Hosts) return true;
        var fsm = Watched.FirstOrDefault(w => w.Value == name).Key;
        if (fsm == null || fsm.GetState(state) == null || fsm.Owner is { isActiveAndEnabled: false }) return true;
        // between rooms nothing is set (a reload under way would take it apart)
        if (HeroController.SilentInstance is { cState.transitioning: true }) return true;
        Following.Add(fsm);
        Enter(fsm, state, seed);
        return true;
    }

    /// <summary>
    /// Enters a state: a told one under its seed (null: this game's own, which picks and tells its own). The FSM is
    /// entered as running, as its own update runs it: an event its state's actions send on entering (the Cogwork
    /// Dancers' Light Open: Refight -> FINISHED) only marks the step, so the state's later actions are skipped as in
    /// the host's game. Entered from outside, PlayMaker's Fsm.Event took the step at once, the held one too, and the
    /// actions ran on: the friend's game played the first meeting's light and fader eases, cut off and stuck.
    /// </summary>
    private static void Enter(Fsm fsm, string state, ushort? seed) {
        _telling = seed != null;
        _toldSeed = seed ?? 0;
        Held.Remove(fsm);
        Stepped.Remove(fsm);
        SwitchTo(fsm) = null;
        FsmExecutionStack.PushFsm(fsm);
        try {
            fsm.SetState(state);
        } finally {
            FsmExecutionStack.PopFsm();
            _telling = false;
        }
    }

    /// <summary>
    /// Harmony prefix on Fsm.DoTransition: a following conductor takes no step of its own (an event, a wait's end, a
    /// random pick of its next state); the scene host's game tells it each one. The step is held, not dropped: the FSM
    /// reads as switching (to its own state), so the rest of the state's actions stop there as they did in the scene
    /// host's game (a Dive Pattern that drew the last pattern again leaves on RETRY before its ATTACK; with the step
    /// dropped the ATTACK went on, and the friend's game fired each dive twice), and the switch itself is skipped
    /// (SwitchPrefix).
    /// </summary>
    public static bool TransitionPrefix(Fsm __instance, ref bool __result) {
        if (Following.Count == 0 || !Following.Contains(__instance)) return true;
        if (__instance.ActiveState != null) {
            SwitchTo(__instance) = __instance.ActiveState;
            Held.Add(__instance);
            Stepped.Add(__instance);
        }
        __result = true;
        return false;
    }

    /// <summary>Harmony prefix on Fsm.SwitchState: a held step is no switch; the FSM stays in its state.</summary>
    public static bool SwitchPrefix(Fsm __instance) {
        if (Held.Count == 0 || !Held.Remove(__instance)) return true;
        SwitchTo(__instance) = null;
        return false;
    }

    /// <summary>
    /// Harmony prefix on FsmState.OnEnter: a conductor's state is entered under a seed, the scene host's own told to the
    /// room, a told one's the scene host's; Unity's Random is put back after (the postfix).
    /// </summary>
    public static void EnterPrefix(FsmState __instance, out Random.State? __state) {
        __state = null;
        if (Watched.Count == 0 || __instance.Fsm is not { } fsm || !Watched.TryGetValue(fsm, out var name)) return;
        ushort seed;
        if (_telling) {
            seed = _toldSeed;
        } else if (Send != null && Hosts) {
            seed = (ushort) Random.Range(0, 65536);
            Send(_scene!, name, __instance.Name, seed);
        } else {
            return;
        }

        __state = Random.state;
        Random.InitState(seed);
    }

    /// <summary>Harmony postfix on FsmState.OnEnter: Unity's Random as it was before a conductor's seeded enter.</summary>
    public static void EnterPostfix(Random.State? __state) {
        if (__state is { } saved) Random.state = saved;
    }
}
