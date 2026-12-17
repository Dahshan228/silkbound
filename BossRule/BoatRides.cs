using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using SSMP.Util;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) A boatbug trip takes every player in the room along (the user's call, 2026-12-17: "ride together").
/// The boat (Bay Boatbug Boat; on the town's dock Bay Boatbug Shop, its Control the same) is in every dock room of the Sea of Sorrow and goes where its rider's own
/// BayBoatbugTargetScene says (a personal value), by the door its talk set (Door Name: door_arriveByBoat from the town's
/// dock, door_arriveAtBay back to it, door_arriveAtBay_BlueIslandReady once the lightning shield is on). Before, the
/// rider went alone: from an island the friend saw them glide off over the water with no boat under them while the
/// friend's own boat stayed at the dock.
/// The rider's game tells its departure (the state its boat entered on its own) with where it goes; each other game in
/// the room puts its hero where the rider stands, takes the same destination and door, and sets its own boat to that
/// state: its own fade, rowing off and room change play on its own hero, and both arrive by the same door.
/// ponytail: the boatbug's fishing game trip (Bay Boatbug Game Pre) stays each player's own.
/// </summary>
internal static class BoatRides {
    /// <summary>Sends a trip this game's rider set off (null while not connected).</summary>
    public static Action<BoatTrip>? Send;

    /// <summary>The town dock's boatbug sells the trips (Bay Boatbug Shop); an island's waits in its boat.</summary>
    private static readonly string[] BoatNames = ["Bay Boatbug Boat", "Bay Boatbug Shop"];
    private const string FsmName = "Control";

    /// <summary>The states a rider's boat leaves from: the town dock's (Fade Down; the first trip to the blue island's
    /// Fade Down First Blue Travel) and an island's row back (Return Call).</summary>
    private static readonly string[] Departures = ["Fade Down", "Fade Down First Blue Travel", "Return Call"];

    /// <summary>A boat already in one of these is on its way: a second trip told to it is not taken.</summary>
    private static readonly string[] Underway = [
        "Fade Down", "Fade Down First Blue Travel", "Return Call", "Row Anim Start", "Return Leave 1", "Return Leave 2",
        "Do Special Return?", "Return Audio", "Time Passes", "Load Scene"
    ];

    private static readonly List<(PlayMakerFSM Fsm, Action<FsmState> Handler)> Hooks = new();
    private static string? _scene;
    private static float _nextFind, _lookUntil;
    private static bool _following;

    /// <summary>Once per frame while connected: the room's boats are watched (looked for twice a second for the first
    /// 10 s in the Sea's rooms; the room's parts can load a moment after it).</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            Unhook();
            _scene = scene;
            _lookUntil = Time.unscaledTime + 10f;
        }

        if (scene == null || !scene.StartsWith("Bay_") || Hooks.Count > 0 || Time.unscaledTime < _nextFind ||
            Time.unscaledTime > _lookUntil) return;
        _nextFind = Time.unscaledTime + 0.5f;
        foreach (var fsm in Boats()) {
            Action<FsmState> handler = state => Entered(fsm, state);
            fsm.Fsm.StateChanged += handler;
            Hooks.Add((fsm, handler));
        }
    }

    /// <summary>The connection ended: nothing is watched.</summary>
    public static void Unhook() {
        foreach (var (fsm, handler) in Hooks.Where(h => h.Fsm != null)) fsm.Fsm.StateChanged -= handler;
        Hooks.Clear();
        _scene = null;
    }

    private static IEnumerable<PlayMakerFSM> Boats() =>
        UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(f => f.FsmName == FsmName && BoatNames.Contains(f.gameObject.name));

    /// <summary>This game's boat entered a state: a departure its own rider set off goes to the room.</summary>
    private static void Entered(PlayMakerFSM fsm, FsmState state) {
        if (_following || Send == null || !Departures.Contains(state.Name)) return;
        if (HeroController.SilentInstance is not { } hero || _scene == null) return;
        var position = hero.transform.position;
        Send(new BoatTrip {
            Scene = _scene,
            Boat = PathOf(fsm.transform),
            State = state.Name,
            Target = PlayerData.instance.GetString("BayBoatbugTargetScene") ?? "",
            Door = fsm.FsmVariables.GetFsmString("Door Name")?.Value ?? "",
            Special = fsm.FsmVariables.GetFsmBool("Do Special Return")?.Value ?? false,
            FacingRight = hero.cState.facingRight,
            X = position.x,
            Y = position.y
        });
        Debug.Log($"[BossRule] Boat trip from {_scene} ({state.Name}) to " +
                  $"{PlayerData.instance.GetString("BayBoatbugTargetScene")}: the room comes along");
    }

    /// <summary>Another player in this room set a trip off: this game's hero goes along on its own boat.</summary>
    public static void Received(BoatTrip trip) {
        if (trip.Scene != GameManager.SilentInstance?.sceneName) return;
        var fsm = Boats().FirstOrDefault(f => PathOf(f.transform) == trip.Boat && f.isActiveAndEnabled);
        if (fsm == null) {
            Debug.Log($"[BossRule] Boat trip from {trip.Scene}: no boat {trip.Boat} here");
            return;
        }

        // a player busy elsewhere (a talk, a menu, a cutscene: the hero takes no input) stays, as does a boat on its way
        if (HeroController.SilentInstance is not { acceptingInput: true } hero || hero.cState.transitioning ||
            hero.cState.dead || hero.cState.hazardRespawning || Underway.Contains(fsm.ActiveStateName)) {
            Debug.Log($"[BossRule] Boat trip from {trip.Scene} not taken (boat {fsm.ActiveStateName})");
            return;
        }

        PlayerData.instance.SetString("BayBoatbugTargetScene", trip.Target);
        if (fsm.FsmVariables.GetFsmString("Door Name") is { } door) door.Value = trip.Door;
        if (fsm.FsmVariables.GetFsmBool("Do Special Return") is { } special) special.Value = trip.Special;
        CutsceneFollower.CloseMessages();
        hero.RelinquishControl();
        // beside the rider, on the boat: an island's row back carries the heroes on it at their place on its deck
        if (hero.GetComponent<Rigidbody2D>() is { } body) body.linearVelocity = Vector2.zero;
        hero.transform.position = new Vector3(trip.X, trip.Y, hero.transform.position.z);
        if (trip.FacingRight) hero.FaceRight(); else hero.FaceLeft();

        _following = true;
        try {
            fsm.SetStateAsUpdate(trip.State);
        } finally {
            _following = false;
        }

        Debug.Log($"[BossRule] Boat trip from {trip.Scene} ({trip.State}) taken along to {trip.Target} ({trip.Door})");
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
