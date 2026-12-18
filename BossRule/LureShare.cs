using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using TeamCherry.Splines;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (Silkbound, remote fishing) The Linecaster's lure and line in the other players' games. The fisher's game sends where
/// its lure is while it is out (<see cref="LurePlace"/>); every other game in the room shows a stand-in made from the
/// game's own lure, with everything that acts taken off (no hits, no noise, no physics, no FSM), and the line from the
/// remote Hornet to it. The stand-in keeps the lure's tag, so what looks for a lure finds it: the Blue Angel's intro put
/// its effects at x = 0 in every game but the fisher's.
/// (Silkbound) The stand-in keeps the lure's own FSM, switched off: the fisher's game sends the states its lure enters, and
/// the stand-in plays each one's look and sound only (its splash, plops, nibbles, the hook's flash and loop, the particles,
/// its sprite), never what acts on the world (noise for enemies, events to a hero, physics, the reelbug enemy it catches).
/// </summary>
internal static class LureShare {
    /// <summary>Sends this game's lure place (null while not connected).</summary>
    public static Action<LurePlace>? Send;

    /// <summary>Another player's object in this room, by id (null when not here).</summary>
    public static Func<ushort, GameObject?>? PlayerObject;

    private sealed class Remote {
        public GameObject? Lure, Line, Points, ReelPoint;
        public Transform? Attach;
        public float X, Y, Angle, HeardAt, OutEndedAt = float.NegativeInfinity;
        public bool FlipX, Hooked, Out;
        public PlayMakerFSM? Fsm;
        public GameObject? Catch, TautLine, NibbleFx, HookFx;
        public PlayMakerFSM? TautFsm;
        public bool Taut;
        public float TautX, TautY, TautAngle, TautScaleX, TautScaleY;
        public ushort Seq, Applied;
        public bool AppliedAny;
        public string[] States = [];
        public readonly List<FsmStateAction> InState = new();
        public readonly List<string> Played = new();   // the states played, newest last (the tester's probe reads them)
    }

    private static readonly Dictionary<ushort, Remote> Remotes = new();

    private static HeroController? _hero;
    private static PlayMakerFSM? _toolFsm;
    private static FsmGameObject? _lureVar;
    private static FsmBool? _spawnedVar, _hookedVar;
    private static bool _sending;
    // this game's own lure's states as its FSM enters them (Control), the newest last, numbered
    private static PlayMakerFSM? _ownLureFsm;
    private static Action<FsmState>? _ownLureHandler;
    private static ushort _seq;
    // the hero's taut thread (Linecaster Thread Taut: the line while fishing and hooked) and its own FSM's states
    private static Transform? _ownTaut;
    private static PlayMakerFSM? _ownTautFsm;
    private static Action<FsmState>? _ownTautHandler;
    private static readonly List<string> Recent = new();
    private const int StatesSent = 8;
    private static float _nextSend;

    private static readonly AccessTools.FieldRef<CubicBezierSpline, Transform> StartPoint =
        AccessTools.FieldRefAccess<CubicBezierSpline, Transform>("startPoint");
    private static readonly AccessTools.FieldRef<CubicBezierSpline, Transform> MidPoint1 =
        AccessTools.FieldRefAccess<CubicBezierSpline, Transform>("midPoint1");
    private static readonly AccessTools.FieldRef<CubicBezierSpline, Transform> MidPoint2 =
        AccessTools.FieldRefAccess<CubicBezierSpline, Transform>("midPoint2");
    private static readonly AccessTools.FieldRef<CubicBezierSpline, Transform> EndPoint =
        AccessTools.FieldRefAccess<CubicBezierSpline, Transform>("endPoint");

    /// <summary>A place from another player's game.</summary>
    public static void Received(LurePlace place) {
        if (place.Scene != GameManager.SilentInstance?.sceneName) return;
        if (!Remotes.TryGetValue(place.Player, out var remote)) Remotes[place.Player] = remote = new Remote();
        remote.HeardAt = Time.unscaledTime;
        if (!place.Out) {
            if (remote.Out) remote.OutEndedAt = Time.unscaledTime;
            remote.Out = false;
            return;
        }

        remote.Out = true;
        remote.Seq = place.Seq;
        remote.States = place.States;
        remote.Taut = place.Taut;
        remote.TautX = place.TautX;
        remote.TautY = place.TautY;
        remote.TautAngle = place.TautAngle;
        remote.TautScaleX = place.TautScaleX;
        remote.TautScaleY = place.TautScaleY;
        remote.X = place.X;
        remote.Y = place.Y;
        remote.Angle = place.Angle;
        remote.FlipX = place.FlipX;
        remote.Hooked = place.Hooked;
    }

    /// <summary>Once per frame: this game's lure out, the others' lures and lines where they are.</summary>
    public static void Tick() {
        SendOwn();
        var now = Time.unscaledTime;
        foreach (var (id, remote) in Remotes.ToList()) {
            if (!LureRule.Shows(remote.Out, now - remote.OutEndedAt, now - remote.HeardAt)) {
                Forget(id);
                continue;
            }

            Show(id, remote);
        }
    }

    /// <summary>A player who left the room or the game: its lure and line go.</summary>
    public static void Forget(ushort player) {
        if (!Remotes.TryGetValue(player, out var remote)) return;
        Remotes.Remove(player);
        foreach (var go in new[] { remote.Lure, remote.Line, remote.Points, remote.ReelPoint, remote.TautLine, remote.NibbleFx, remote.HookFx }) {
            if (go) Object.Destroy(go);
        }
    }

    /// <summary>A new room or a disconnect: every remote lure goes, and this game's stream starts over.</summary>
    public static void Clear() {
        foreach (var id in Remotes.Keys.ToList()) Forget(id);
        _sending = false;
    }

    private static void SendOwn() {
        if (Send == null || !FindToolFsm()) {
            _sending = false;
            return;
        }

        var lure = _spawnedVar!.Value ? _lureVar!.Value : null;
        if (lure && lure!.activeInHierarchy) {
            if (Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + LureRule.SendEvery;
            _sending = true;
            WatchOwnLure(lure!);
            var t = lure.transform;
            Send(new LurePlace {
                Scene = GameManager.SilentInstance?.sceneName ?? "", X = t.position.x, Y = t.position.y,
                Angle = t.eulerAngles.z, FlipX = t.lossyScale.x < 0f, Hooked = _hookedVar?.Value ?? false, Out = true,
                Seq = _seq, States = Recent.ToArray(),
                Taut = _ownTaut && _ownTaut!.gameObject.activeInHierarchy,
                TautX = _ownTaut ? _ownTaut!.position.x : 0f, TautY = _ownTaut ? _ownTaut!.position.y : 0f,
                TautAngle = _ownTaut ? _ownTaut!.eulerAngles.z : 0f,
                TautScaleX = _ownTaut ? _ownTaut!.lossyScale.x : 1f, TautScaleY = _ownTaut ? _ownTaut!.lossyScale.y : 1f
            });
        } else if (_sending) {
            _sending = false;
            Send(new LurePlace { Scene = GameManager.SilentInstance?.sceneName ?? "", Out = false });
        }
    }

    /// <summary>This game's lure's own FSM watched: each state it enters is numbered and kept among the newest sent.</summary>
    private static void WatchOwnLure(GameObject lure) {
        if (_ownLureFsm && _ownLureFsm!.gameObject == lure) return;
        if (_ownLureFsm && _ownLureHandler != null) _ownLureFsm!.Fsm.StateChanged -= _ownLureHandler;
        _ownLureFsm = lure.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
        if (!_ownLureFsm) return;
        Recent.Clear();
        _ownLureHandler = state => {
            _seq++;
            Recent.Add(state.Name);
            if (Recent.Count > StatesSent) Recent.RemoveAt(0);
        };
        _ownLureFsm!.Fsm.StateChanged += _ownLureHandler;
        _ownLureHandler(_ownLureFsm.Fsm.ActiveState ?? new FsmState(_ownLureFsm.Fsm) { Name = _ownLureFsm.ActiveStateName });

        // the taut thread's own states too (its pull, nibble, hook and attack flashes), as "taut:<state>"
        var taut = _hero ? _hero!.transform.Find("Tool Effects/Linecaster Thread Taut") : null;
        if (taut == _ownTaut && _ownTautFsm) return;
        if (_ownTautFsm && _ownTautHandler != null) _ownTautFsm!.Fsm.StateChanged -= _ownTautHandler;
        _ownTaut = taut;
        _ownTautFsm = taut ? taut!.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control") : null;
        if (!_ownTautFsm) return;
        _ownTautHandler = state => {
            _seq++;
            Recent.Add("taut:" + state.Name);
            if (Recent.Count > StatesSent) Recent.RemoveAt(0);
        };
        _ownTautFsm!.Fsm.StateChanged += _ownTautHandler;
    }

    /// <summary>This game's hero's FSM that runs the Linecaster (the tool_attacks template: its lure is the
    /// "Linecaster Lure" variable, never a tag search, so a stand-in is never taken for this game's own lure).</summary>
    private static bool FindToolFsm() {
        var hero = HeroController.SilentInstance;
        if (!hero) return false;
        if (hero == _hero && _toolFsm) return true;
        _hero = hero;
        _toolFsm = hero!.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmVariables.FindFsmGameObject("Linecaster Lure") != null);
        if (!_toolFsm) return false;
        _lureVar = _toolFsm!.FsmVariables.FindFsmGameObject("Linecaster Lure");
        _spawnedVar = _toolFsm.FsmVariables.FindFsmBool("Linecaster Spawned");
        _hookedVar = _toolFsm.FsmVariables.FindFsmBool("Linecaster Hooked");
        return _spawnedVar != null;
    }

    private static void Show(ushort id, Remote remote) {
        if (!remote.Lure && !MakeLure(id, remote)) return;
        var t = remote.Lure!.transform;
        var (x, y) = LureRule.Toward(t.position.x, t.position.y, remote.X, remote.Y, Time.unscaledDeltaTime);
        t.position = new Vector3(x, y, t.position.z);
        t.rotation = Quaternion.Euler(0f, 0f, remote.Angle);
        var s = t.localScale;
        t.localScale = new Vector3(Mathf.Abs(s.x) * (remote.FlipX ? -1f : 1f), s.y, s.z);
        PlayStates(remote);

        var player = PlayerObject?.Invoke(id);
        if (!player) {
            if (remote.Line) remote.Line!.SetActive(false);
            return;
        }

        if (!remote.Line && !MakeLine(remote, player!)) return;
        // the taut thread while the fisher's line is taut (fishing, hooked): straight, its own glints; else the loose one
        if (remote.Taut && (remote.TautLine || MakeTaut(remote))) {
            var tt = remote.TautLine!.transform;
            tt.position = new Vector3(remote.TautX, remote.TautY, tt.position.z);
            tt.rotation = Quaternion.Euler(0f, 0f, remote.TautAngle);
            tt.localScale = new Vector3(remote.TautScaleX, remote.TautScaleY, 1f);
            if (!remote.TautLine.activeSelf) remote.TautLine.SetActive(true);
            if (remote.Line!.activeSelf) remote.Line.SetActive(false);
            return;
        }
        if (remote.TautLine && remote.TautLine!.activeSelf) remote.TautLine.SetActive(false);
        var start = remote.ReelPoint!.transform.position;
        var end = remote.Attach ? remote.Attach!.position : t.position;
        var (x1, y1, x2, y2) = LureRule.MidPoints(start.x, start.y, end.x, end.y, remote.Hooked);
        var points = remote.Points!.transform;
        points.GetChild(0).position = start;
        points.GetChild(1).position = new Vector3(x1, y1, start.z);
        points.GetChild(2).position = new Vector3(x2, y2, start.z);
        points.GetChild(3).position = end;
        if (!remote.Line!.activeSelf) remote.Line.SetActive(true);
    }

    /// <summary>The stand-in: this game's own lure prefab (the hero FSM's Caster Throw spawn), made under a hidden
    /// parent so nothing on it wakes, then stripped to its look: its sprite, its tag, its Thread Attach Point, its sounds
    /// (at <see cref="RemoteVolume"/>), its effect parts, and its own FSM switched off (<see cref="Enter"/>).</summary>
    private static bool MakeLure(ushort id, Remote remote) {
        if (!FindToolFsm()) return false;
        var prefab = _toolFsm!.FsmStates.FirstOrDefault(s => s.Name == "Caster Throw")?.Actions
            .OfType<SpawnObjectFromGlobalPool>().Select(a => a.gameObject.Value).FirstOrDefault(go => go);
        if (!prefab) return false;

        var hidden = new GameObject("Lure Stand-in Maker");
        hidden.SetActive(false);
        var lure = Object.Instantiate(prefab, hidden.transform);
        lure!.name = $"Linecaster Lure (remote {id})";
        // what its Init switches off (its damager and colliders, the hook's flash); no part touches the world
        foreach (Transform child in lure.transform) {
            if (child.name is "Enemy Damager" or "Hook Effect" or "Attack Effect" || child.name.StartsWith("Collider")) child.gameObject.SetActive(false);
        }
        foreach (var c in lure.GetComponentsInChildren<Collider2D>(true)) Object.DestroyImmediate(c);
        foreach (var p in lure.GetComponentsInChildren<ParticleSystem>(true)) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (var a in lure.GetComponentsInChildren<AudioSource>(true)) a.volume *= RemoteVolume;

        // behaviours first (some require the body or a collider), the sprite, its mesh, its sounds and its FSM kept
        var fsm = lure.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
        foreach (var c in lure.GetComponents<Component>().Reverse()) {
            if (c is Transform or MeshFilter or MeshRenderer or tk2dSprite or tk2dSpriteAnimator or AudioSource || c == fsm) continue;
            try { Object.DestroyImmediate(c); } catch (Exception) { if (c is Behaviour b) b.enabled = false; }
        }

        // switched off before it wakes: its Awake readies it (Init), its Start (the running) never comes
        if (fsm) fsm!.enabled = false;
        lure.transform.SetParent(null, false);
        Object.Destroy(hidden);
        if (fsm) {
            if (!fsm!.Fsm.Initialized) fsm.Fsm.Init(fsm);
            foreach (var action in fsm.FsmStates.SelectMany(s => s.Actions)) {
                foreach (var field in action.GetType().GetFields()) {
                    if (field.FieldType == typeof(FsmFloat) && field.Name.Equals("volume", StringComparison.OrdinalIgnoreCase) &&
                        field.GetValue(action) is FsmFloat { UseVariable: false } volume) volume.Value *= RemoteVolume;
                }
            }
            remote.Fsm = fsm;
        }
        lure.transform.position = new Vector3(remote.X, remote.Y, prefab!.transform.position.z);
        remote.Lure = lure;
        remote.Attach = lure.transform.Find("Thread Attach Point");
        // every state told so far plays (the first place carries the cast's first ones: its kind's sprite)
        remote.Applied = (ushort) (remote.Seq - remote.States.Length);
        remote.AppliedAny = true;
        return true;
    }

    /// <summary>The other players' lure sounds, against the fisher's own (the user's call, 2026-12-17: quieter): a bite
    /// heard over there is not taken for one's own; the screen's shake and the pad's rumble stay the fisher's.</summary>
    private const float RemoteVolume = 0.5f;

    /// <summary>The action types a stand-in plays of its fisher's lure's states: sounds, particles, its own parts on or
    /// off, its sprite, a splash spawned, and the variables those name. Nothing that makes noise for enemies, sends a
    /// hero an event, shakes the screen or moves a body.</summary>
    private static readonly HashSet<string> LookActions = [
        "AudioPlaySimple", "AudioPlayRandom", "AudioPlayInState", "AudioStop", "PlayAudioEvent", "PlayAudioEventRandom",
        "PlayAudioEventV2", "PlayParticleEmitter", "PlayParticleEmitterInState", "StopParticleEmitter", "ActivateGameObject",
        "SetMeshRenderer", "Tk2dSpriteSetId", "SetGameObject", "SpawnObjectFromGlobalPool"
    ];

    /// <summary>The states in which a caught reelbug hangs on the fisher's lure (Set Reelbug's spawn, parented to it).</summary>
    private static readonly HashSet<string> CatchStates = ["Set Reelbug", "Set Boss", "SFX Type", "SFX Water", "Reel Start", "Reeling"];

    /// <summary>The stand-in plays the states its fisher's lure entered since the last it played, in order.</summary>
    private static void PlayStates(Remote remote) {
        if (remote.States.Length == 0) return;
        var first = (ushort) (remote.Seq - remote.States.Length + 1);
        for (var i = 0; i < remote.States.Length; i++) {
            var seq = (ushort) (first + i);
            var ahead = (ushort) (seq - remote.Applied);
            if (remote.AppliedAny && (ahead == 0 || ahead > 0x7FFF)) continue;
            var state = remote.States[i];
            if (state.StartsWith("taut:")) {
                TautTold(remote, state.Substring(5));
                continue;
            }
            Enter(remote, state);
            // the rod's flash at the remote Hornet, as the fisher's hero shows it on a nibble and a bite
            if (state is "Nibble" or "False Nibble") Flash(remote.NibbleFx);
            if (state == "Hooked") Flash(remote.HookFx);
        }
        remote.Applied = remote.Seq;
        remote.AppliedAny = true;
        foreach (var action in remote.InState.ToList()) {
            try { action.OnUpdate(); } catch (Exception) { remote.InState.Remove(action); }
        }
    }

    /// <summary>One state of the fisher's lure, on its stand-in: the last state's lasting actions end (a hook's loop, its
    /// particles), then this one's look and sound play.</summary>
    private static void Enter(Remote remote, string state) {
        foreach (var action in remote.InState) {
            try { action.OnExit(); } catch (Exception) { /* its part may be gone */ }
        }
        remote.InState.Clear();
        ShowCatch(remote, CatchStates.Contains(state));
        remote.Played.Add(state);
        if (remote.Played.Count > 40) remote.Played.RemoveAt(0);
        if (remote.Fsm?.Fsm.GetState(state) is not { } told) return;
        foreach (var action in told.Actions) {
            if (!action.Enabled || !LookActions.Contains(action.GetType().Name) || !Within(action, remote.Lure!)) continue;
            try {
                action.Finished = false;
                action.OnEnter();
            } catch (Exception e) {
                Debug.Log($"[BossRule] A remote lure's {action.GetType().Name} ({state}) did not play: {e.GetBaseException().Message}");
                continue;
            }
            if (action is SpawnObjectFromGlobalPool { storeObject.Value: { } made }) {
                foreach (var a in made.GetComponentsInChildren<AudioSource>()) a.volume *= RemoteVolume;
            }
            if (!action.Finished) remote.InState.Add(action);
        }
    }

    /// <summary>Whether an action acts on the stand-in only (it or its parts); a spawn only for an effect (no enemy:
    /// Set Reelbug's reelbug is shown by <see cref="ShowCatch"/>).</summary>
    private static bool Within(FsmStateAction action, GameObject lure) {
        if (action is SpawnObjectFromGlobalPool spawn) {
            var prefab = spawn.gameObject.Value;
            return prefab && !prefab!.GetComponentInChildren<HealthManager>(true) && !prefab.name.Contains("Reelbug");
        }
        foreach (var field in action.GetType().GetFields()) {
            var target = field.GetValue(action) switch {
                FsmOwnerDefault owner => action.Fsm.GetOwnerDefaultTarget(owner),
                FsmGameObject { UseVariable: false } go => go.Value,
                _ => null
            };
            if (target && target != lure && !target!.transform.IsChildOf(lure.transform)) return false;
        }
        return true;
    }

    /// <summary>The caught reelbug on the stand-in while its fisher reels it in: a look-only copy of the lure's Set
    /// Reelbug spawn (the game's reelbug, its sprite only), at the lure as the fisher's hangs.</summary>
    private static void ShowCatch(Remote remote, bool shown) {
        if (!shown) {
            if (remote.Catch) Object.Destroy(remote.Catch);
            remote.Catch = null;
            return;
        }
        if (remote.Catch || remote.Fsm == null) return;
        var prefab = remote.Fsm.Fsm.GetState("Set Reelbug")?.Actions.OfType<SpawnObjectFromGlobalPool>()
            .Select(a => a.gameObject.Value).FirstOrDefault(go => go);
        if (!prefab) return;
        var hidden = new GameObject("Reelbug Stand-in Maker");
        hidden.SetActive(false);
        var bug = Object.Instantiate(prefab, hidden.transform);
        bug!.name = "Reelbug (remote catch)";
        foreach (var c in bug.GetComponentsInChildren<Component>(true).Reverse()) {
            if (c is Transform or MeshFilter or MeshRenderer or tk2dSprite or tk2dSpriteAnimator or SpriteRenderer) continue;
            try { Object.DestroyImmediate(c); } catch (Exception) { if (c is Behaviour b) b.enabled = false; }
        }
        bug.transform.SetParent(remote.Lure!.transform, false);
        bug.transform.localPosition = Vector3.zero;
        Object.Destroy(hidden);
        remote.Catch = bug;
    }

    /// <summary>A copy of this game's hero's own taut thread (Linecaster Thread Taut: a sprite with its own glint FSM),
    /// at the scene's root, placed each frame as the fisher's is.</summary>
    private static bool MakeTaut(Remote remote) {
        var hero = HeroController.SilentInstance;
        var taut = hero ? hero!.transform.Find("Tool Effects/Linecaster Thread Taut") : null;
        if (!taut) return false;
        var copy = Object.Instantiate(taut!.gameObject);
        copy.name = "Linecaster Thread Taut (remote)";
        copy.transform.SetParent(null, false);
        remote.TautLine = copy;
        remote.TautFsm = copy.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
        return true;
    }

    /// <summary>The fisher's taut thread entered a state: its copy here plays it by the event that leads there (its own
    /// glints run by themselves).</summary>
    private static void TautTold(Remote remote, string state) {
        remote.Played.Add("taut:" + state);
        var told = state switch { "Pull" => "PULL", "Nibble" => "NIBBLE", "Hook" => "HOOK", "Attack" => "ATTACK", "Settle" => "UNHOOK", _ => null };
        if (told != null && remote.TautFsm && remote.TautFsm!.isActiveAndEnabled) remote.TautFsm.SendEvent(told);
    }

    /// <summary>A copy of one of this game's hero's rod effects (a sprite that plays and switches itself off), on the
    /// remote Hornet where this hero has it (mirrored by her facing), off until <see cref="Flash"/>.</summary>
    private static GameObject? RodEffect(HeroController hero, GameObject player, string name) {
        var source = hero.transform.Find("Tool Effects/" + name);
        if (!source) return null;
        var fx = Object.Instantiate(source!.gameObject, player.transform, false);
        fx.name = name + " (remote)";
        fx.transform.localPosition = hero.transform.InverseTransformPoint(source.position);
        fx.SetActive(false);
        return fx;
    }

    private static void Flash(GameObject? fx) {
        if (!fx) return;
        fx!.SetActive(false);
        fx.SetActive(true);
    }

    /// <summary>The line: a copy of this game's hero's loose thread (a CubicBezierSpline mesh), its four points ours,
    /// from the remote Hornet's reel point (this hero's, mirrored by the remote's facing) to the stand-in.</summary>
    private static bool MakeLine(Remote remote, GameObject player) {
        var hero = HeroController.SilentInstance;
        var thread = hero ? hero!.transform.Find("Tool Effects/Linecaster Thread Loose") : null;
        var reel = hero ? hero!.transform.Find("Tool Effects/Linecaster Reel Point") : null;
        if (!thread || !reel || thread!.GetComponent<CubicBezierSpline>() == null) return false;

        remote.NibbleFx = RodEffect(hero!, player, "Linecaster Nibble Effect");
        remote.HookFx = RodEffect(hero!, player, "Linecaster Hook Effect");
        remote.ReelPoint = new GameObject("Lure Reel Point");
        remote.ReelPoint.transform.SetParent(player.transform, false);
        remote.ReelPoint.transform.localPosition = hero!.transform.InverseTransformPoint(reel!.position);

        remote.Points = new GameObject("Lure Line Points");
        for (var i = 0; i < 4; i++) new GameObject($"Point {i}").transform.SetParent(remote.Points.transform, false);

        // at the root (identity): the mesh is drawn from world points, not mirrored by the remote player's facing
        var line = Object.Instantiate(thread.gameObject);
        line.SetActive(false);
        line.name = "Linecaster Thread (remote)";
        line.transform.SetParent(null, false);
        line.transform.position = Vector3.zero;
        line.transform.rotation = Quaternion.identity;
        line.transform.localScale = Vector3.one;
        var spline = line.GetComponent<CubicBezierSpline>();
        var p = remote.Points.transform;
        StartPoint(spline) = p.GetChild(0);
        MidPoint1(spline) = p.GetChild(1);
        MidPoint2(spline) = p.GetChild(2);
        EndPoint(spline) = p.GetChild(3);
        remote.Line = line;
        return true;
    }
}
