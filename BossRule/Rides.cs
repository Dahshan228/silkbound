using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HutongGames.PlayMaker;
using SSMP.Util;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) A Sea of Sorrow vehicle takes every player in the room along (the user's calls, 2026-12-17: "ride
/// together", for the boatbug's ferry, then for the submersible and the boatbug's fishing game too). The rider's game
/// tells its departure (the state its vehicle's FSM entered on its own) with the values that say where it goes; each other
/// game in the room whose hero takes input puts its hero where the rider stands (the ferry, the fishing game), copies
/// those values and sets its own vehicle to that state: its own fade, ride and room change play on its own hero, and all
/// arrive together by the same door. Before, the rider went alone: from an island the friend saw them glide off over the
/// water with no boat under them, and in the submersible the friend stayed aboard a vessel that had left.
/// </summary>
internal static class Rides {
    /// <summary>Sends a trip this game's rider set off (null while not connected).</summary>
    public static Action<RideTrip>? Send;

    /// <param name="Objects">The vehicle's objects (an FSM of that name on one of them).</param>
    /// <param name="Scene">The one room it is in, or null for any of the Sea's.</param>
    /// <param name="Departures">The states a rider's vehicle leaves from.</param>
    /// <param name="Underway">States of a vehicle on its way: a second trip told to it is not taken.</param>
    /// <param name="Values">"fsm:name" (the FSM's variable) or "pd:name" (a PlayerData string) its trip goes by.</param>
    /// <param name="Beside">Whether the other heroes go to where the rider stands (on the boat).</param>
    /// <param name="Aside">Where a hero that came along steps to (x) once it takes input in <paramref name="Arrives"/>:
    /// the fishing game puts every hero on one spot of its boat's deck, where two stood as one until one moved.</param>
    private sealed record Vehicle(string Name, string[] Objects, string Fsm, string? Scene, string[] Departures,
        string[] Underway, string[] Values, bool Beside, string? Arrives = null, float Aside = 0f);

    private static readonly Vehicle[] Vehicles = [
        // the ferry: the town dock's boatbug sells the trips (Bay Boatbug Shop), an island's waits in its boat; it goes
        // where its rider's own BayBoatbugTargetScene says, by the door its talk set (door_arriveByBoat from the town,
        // door_arriveAtBay back, door_arriveAtBay_BlueIslandReady once the lightning shield is on)
        new("ferry", ["Bay Boatbug Boat", "Bay Boatbug Shop"], "Control", null,
            ["Fade Down", "Fade Down First Blue Travel", "Return Call"],
            ["Fade Down", "Fade Down First Blue Travel", "Return Call", "Row Anim Start", "Return Leave 1", "Return Leave 2",
             "Do Special Return?", "Return Audio", "Time Passes", "Load Scene"],
            ["pd:BayBoatbugTargetScene", "fsm:Door Name", "fsm:Do Special Return"], true),
        // the boatbug's fishing game: out to Bay_Open_Sea (door_startGame), back to the town's dock after it
        new("fishing game", ["Bay Boatbug Game Pre"], "Dialogue", "Bay_01", ["Fade Down"], ["Fade Down", "Load Next Scene"],
            [], true, "Bay_Open_Sea", 1.8f),
        // the submersible: its map's pick (Target Location, This Location) and the room it goes to (To Scene), through
        // Cinematic_Submarine_travel; each hero stays where it stands aboard
        new("submersible", ["Machine"], "Sub Map", "Bay_Submersible", ["Fade Start"],
            ["Fade Start", "Set Respawn", "Armada Saves", "Fade Wait Short", "Fade Wait", "Check First Travel", "Load Next Scene"],
            ["fsm:Target Location", "fsm:This Location", "fsm:To Scene"], false)
    ];

    private static readonly List<(PlayMakerFSM Fsm, Action<FsmState> Handler)> Hooks = new();
    private static string? _scene;
    private static float _nextFind, _lookUntil;
    private static bool _following;
    private static (string Scene, float X)? _aside;

    /// <summary>Once per frame while connected: the room's vehicles are watched (looked for twice a second for the first
    /// 10 s in the Sea's rooms; the room's parts can load a moment after it).</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            Unhook();
            _scene = scene;
            _lookUntil = Time.unscaledTime + 10f;
        }

        StepAside(scene);
        if (scene == null || !scene.StartsWith("Bay_") || Hooks.Count > 0 || Time.unscaledTime < _nextFind ||
            Time.unscaledTime > _lookUntil) return;
        _nextFind = Time.unscaledTime + 0.5f;
        foreach (var (fsm, vehicle) in InRoom(scene)) {
            Action<FsmState> handler = state => Entered(fsm, vehicle, state);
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

    private static IEnumerable<(PlayMakerFSM, Vehicle)> InRoom(string scene) =>
        UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(f => (f, Vehicles.FirstOrDefault(v => (v.Scene == null || v.Scene == scene) && v.Fsm == f.FsmName &&
                                                          v.Objects.Contains(f.gameObject.name))))
            .Where(p => p.Item2 != null)!;

    /// <summary>This game's vehicle entered a state: a departure its own rider set off goes to the room.</summary>
    private static void Entered(PlayMakerFSM fsm, Vehicle vehicle, FsmState state) {
        if (_following || Send == null || !vehicle.Departures.Contains(state.Name)) return;
        if (HeroController.SilentInstance is not { } hero || _scene == null) return;
        var position = hero.transform.position;
        var values = vehicle.Values.Select(v => v + "=" + Read(fsm, v)).ToArray();
        Send(new RideTrip {
            Scene = _scene, Vehicle = PathOf(fsm.transform), State = state.Name, Values = values,
            FacingRight = hero.cState.facingRight, X = position.x, Y = position.y
        });
        Debug.Log($"[BossRule] {vehicle.Name} trip from {_scene} ({state.Name}; {string.Join(", ", values)}): the room comes along");
    }

    /// <summary>Another player in this room set a trip off: this game's hero goes along on its own vehicle.</summary>
    public static void Received(RideTrip trip) {
        if (trip.Scene != GameManager.SilentInstance?.sceneName) return;
        var (fsm, vehicle) = InRoom(trip.Scene).FirstOrDefault(p => PathOf(p.Item1.transform) == trip.Vehicle && p.Item1.isActiveAndEnabled);
        if (fsm == null || vehicle == null) {
            Debug.Log($"[BossRule] Trip from {trip.Scene}: no {trip.Vehicle} here");
            return;
        }

        // a player busy elsewhere (a talk, a menu, a cutscene: the hero takes no input) stays, as does a vehicle on its way
        if (HeroController.SilentInstance is not { acceptingInput: true } hero || hero.cState.transitioning ||
            hero.cState.dead || hero.cState.hazardRespawning || vehicle.Underway.Contains(fsm.ActiveStateName)) {
            Debug.Log($"[BossRule] {vehicle.Name} trip from {trip.Scene} not taken ({fsm.ActiveStateName})");
            return;
        }

        foreach (var value in trip.Values) {
            var at = value.IndexOf('=');
            if (at > 0) Write(fsm, value.Substring(0, at), value.Substring(at + 1));
        }

        CutsceneFollower.CloseMessages();
        hero.RelinquishControl();
        if (vehicle.Beside) {
            // beside the rider, on the boat: an island's row back carries the heroes on it at their place on its deck
            if (hero.GetComponent<Rigidbody2D>() is { } body) body.linearVelocity = Vector2.zero;
            hero.transform.position = new Vector3(trip.X, trip.Y, hero.transform.position.z);
            if (trip.FacingRight) hero.FaceRight(); else hero.FaceLeft();
        }

        _aside = vehicle.Arrives is { } arrives ? (arrives, vehicle.Aside) : null;
        _following = true;
        try {
            fsm.SetStateAsUpdate(trip.State);
        } catch (Exception e) {
            // the hero's control was taken above for the ride: a ride that never started gives it back
            Debug.Log($"[BossRule] {vehicle.Name} trip from {trip.Scene} could not start here: {e.GetBaseException().Message}");
            hero.RegainControl();
            return;
        } finally {
            _following = false;
        }

        Debug.Log($"[BossRule] {vehicle.Name} trip from {trip.Scene} ({trip.State}) taken along ({string.Join(", ", trip.Values)})");
    }

    /// <summary>A hero that came along on a trip with a step aside: once it takes input there, it steps.</summary>
    private static void StepAside(string? scene) {
        if (_aside is not { } aside || scene == null) return;
        if (!scene.StartsWith("Bay_") || scene == "Bay_01" && aside.Scene != "Bay_01") return;
        if (scene != aside.Scene) { _aside = null; return; }
        if (HeroController.SilentInstance is not { acceptingInput: true, cState.onGround: true } hero) return;
        _aside = null;
        var p = hero.transform.position;
        hero.transform.position = new Vector3(p.x + aside.X, p.y, p.z);
        Debug.Log($"[BossRule] Came along to {scene}: a step aside ({aside.X:0.0})");
    }

    /// <summary>A value as text: a PlayerData string, or an FSM variable (an enum by its number).</summary>
    private static string Read(PlayMakerFSM fsm, string key) {
        if (key.StartsWith("pd:")) return PlayerData.instance.GetString(key.Substring(3)) ?? "";
        var v = fsm.FsmVariables.GetVariable(key.Substring(4));
        return v switch {
            FsmEnum e => Convert.ToInt32(e.Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            FsmFloat f => f.Value.ToString(CultureInfo.InvariantCulture),
            null => "",
            _ => Convert.ToString(v.RawValue, CultureInfo.InvariantCulture) ?? ""
        };
    }

    private static void Write(PlayMakerFSM fsm, string key, string text) {
        if (key.StartsWith("pd:")) {
            PlayerData.instance.SetString(key.Substring(3), text);
            return;
        }

        switch (fsm.FsmVariables.GetVariable(key.Substring(4))) {
            case FsmString s: s.Value = text; break;
            case FsmBool b: b.Value = bool.Parse(text); break;
            case FsmInt i: i.Value = int.Parse(text, CultureInfo.InvariantCulture); break;
            case FsmFloat f: f.Value = float.Parse(text, CultureInfo.InvariantCulture); break;
            case FsmEnum e: e.Value = (Enum) Enum.ToObject(e.EnumType, int.Parse(text, CultureInfo.InvariantCulture)); break;
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
