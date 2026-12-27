using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.47) The climb out of the rising lava (Bone_East_LavaChallenge) is one climb for everyone in the room. Each game
/// ran its own lava, after its own hero only: the other hero stood in lava on this screen, and a fall counted for no one
/// else. Now the lava is after the lowest player still climbing. Who falls in (or dies some other way) is out: hidden,
/// watching a friend. Once the lava is at its end with someone up there, those who are out stand next to them; with
/// everyone out, all start again at the bottom, by the game's own reset after a fall (its platforms and walls come back
/// on HAZARD RESPAWNED). A player alone in the room has the game's own climb.
/// </summary>
internal static class LavaClimb {
    public const string Room = "Bone_East_LavaChallenge";
    private static readonly string[] Rising = ["Rise Slow", "Rise Normal", "Catchup", "Rise Near"];
    private static readonly string[] Falls = ["LAVA DEATH", "KNIGHT SPIKE HIT"];
    private static readonly Vector3 Bottom = new(14.7f, 6.5f), Top = new(10.4f, 244.4f); // the room's own respawn markers

    public static Action<LavaNews>? Send;
    public static Func<bool>? SceneHost;

    private static IClientManager? _client;
    private static LavaClimbRule? _climb;
    private static PlayMakerFSM? _lava;
    private static Transform? _prey, _eye;                        // whom the lava is after; whom the camera is on
    private static readonly List<Action> Undo = [];               // the room's machines as the game made them
    private static readonly HashSet<ushort> Hidden = [];
    private static bool _held;                                    // out, and the game's own fall is over
    private static float _nextLook, _nextSend, _hostY, _hostAt = -1f;

    /// <summary>Whether this game's player is out of the climb.</summary>
    public static bool IsOut => _climb?.IsOut(LavaClimbRule.Self) == true;

    /// <summary>Whether another player is out of the climb in this room.</summary>
    public static bool Fell(ushort id) => _climb?.IsOut(id) == true;

    public static void Connect(IClientManager client) => _client = client;

    /// <summary>The room is left, loaded again or the connection is gone.</summary>
    public static void Reset() {
        if (IsOut && HeroController.SilentInstance is { } hero) ComeBack(hero, hero.transform.position);
        End();
        _lava = null;
    }

    /// <summary>Prefix on <c>HeroController.DieFromHazard</c>: the lava has this game's hero. The game's own fall plays.</summary>
    public static void HazardPrefix(GlobalEnums.HazardType hazardType) {
        if (hazardType == GlobalEnums.HazardType.LAVA) GoOut();
    }

    /// <summary>From <see cref="Spectate.DiePrefix"/>: a death in the climb with a friend still in it is a fall too.</summary>
    public static bool TakesDeath(HeroController hero, bool nonLethal) {
        if (IsOut) return true;
        if (nonLethal || _climb?.FriendClimbs != true) return false;
        GoOut();
        Hold(hero);
        return true;
    }

    private static void GoOut() {
        if (_climb is not { Shared: true } climb || IsOut) return;
        climb.Out(LavaClimbRule.Self);
        PlayerData.instance.SetHazardRespawn(Top, true); // not at a marker the lava has already covered
        Send?.Invoke(new LavaNews { Kind = LavaKind.Out });
        Debug.Log("[BossRule] Lava climb: out");
    }

    public static void Received(LavaNews news) {
        if (_climb is not { } climb) return;
        switch (news.Kind) {
            case LavaKind.Out: climb.Out(news.Player); break;
            case LavaKind.Ready: climb.Ready(news.Player); break;
            case LavaKind.Height: (_hostY, _hostAt) = (news.Y, Time.unscaledTime); break;
        }
    }

    public static void Tick() {
        if (GameManager.SilentInstance?.sceneName != Room || _client == null || HeroController.SilentInstance is not { } hero) return;
        if (!_lava) {
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + 1f;
            _lava = UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)
                .FirstOrDefault(f => f.FsmName == "Rise Control" && f.gameObject.name == "Rising Lava");
            if (!_lava) return;
        }

        var here = _client.Players.Where(p => p.IsInLocalScene && p.PlayerObject != null).ToList();
        if (_climb == null) {
            // (0.3.50) not once it is won: the win comes from the friend's game while this lava still rises, and the climb
            // was begun and ended again every frame until it stopped
            if (here.Count > 0 && !PlayerData.instance.completedLavaChallenge && Rising.Contains(_lava!.ActiveStateName)) Begin(here.Select(p => p.Id));
            if (_climb == null) return;
        }

        var climb = _climb;
        foreach (var id in climb.Others.Where(id => here.All(p => p.Id != id)).ToList()) climb.Gone(id);

        // the game's own fall is over (or a death was taken): out of play until the climb is decided
        if (IsOut) {
            if (!_held && !hero.cState.hazardDeath && !hero.cState.hazardRespawning && hero.acceptingInput) Hold(hero);
            if (_held) Spectate.ShowHero(hero, false);
        }

        // hidden from the moment they fell, and again if something showed them
        foreach (var id in climb.Others) {
            if (climb.IsOut(id)) {
                Hidden.Add(id);
                Spectate.SetShown(_client, id, false);
            } else if (Hidden.Remove(id)) Spectate.SetShown(_client, id, true);
        }

        var friend = here.Where(p => climb.Others.Contains(p.Id) && !climb.IsOut(p.Id)).Select(p => p.PlayerObject!.transform)
            .OrderByDescending(t => t.position.y).FirstOrDefault();
        var state = _lava!.ActiveStateName;
        if (state is "End" or "Reset Camlocks" || PlayerData.instance.completedLavaChallenge) {
            if (IsOut && !_held) return; // the fall first
            if (IsOut) ComeBack(hero, friend ? friend!.position : Top);
            Debug.Log("[BossRule] Lava climb: done");
            End();
            return;
        }

        if (climb.AllOut) {
            if (state != "Damage Stop") _lava.SetState("Damage Stop"); // it stands still
            if (climb.Restarts) Restart(hero, climb);
            return;
        }

        if (!climb.Shared) { // alone from here on: the game's own climb
            End();
            return;
        }

        var lowest = climb.Lowest(here.Select(p => (p.Id, p.PlayerObject!.transform.position.y))
            .Append((LavaClimbRule.Self, hero.transform.position.y)));
        if (lowest is { } y) _prey!.position = new Vector3(hero.transform.position.x, y);
        _eye!.position = IsOut && friend ? friend!.position : hero.transform.position;
        if (IsOut && friend) SpectateCamera.Follow(friend);
        KeepLevel();
    }

    private static void Begin(IEnumerable<ushort> others) {
        _climb = new LavaClimbRule(others);
        _held = false;
        _hostAt = -1f;
        _prey = new GameObject("Silkbound Lava Prey").transform;
        _eye = new GameObject("Silkbound Lava Eye").transform;
        _prey.position = _eye.position = HeroController.instance.transform.position;
        foreach (var state in _lava!.FsmStates.Where(s => Rising.Contains(s.Name))) {
            Chase(state, _prey);
            // one player's fall neither stops the lava nor sets it back
            var own = state.Transitions;
            state.Transitions = own.Where(t => !Falls.Contains(t.EventName)).ToArray();
            Undo.Add(() => state.Transitions = own);
        }

        // nor does a respawn of its own (up at the top) take the stopped lava along: only a restart does
        foreach (var stop in _lava.FsmStates.Where(s => s.Name == "Damage Stop")) {
            var own = stop.Transitions;
            stop.Transitions = [];
            Undo.Add(() => stop.Transitions = own);
        }

        var camera = _lava.GetComponentsInChildren<PlayMakerFSM>(true).FirstOrDefault(f => f.FsmName == "Camera Control");
        foreach (var state in camera?.FsmStates.Where(s => s.Name == "Cam Follow") ?? []) Chase(state, _eye);
        Debug.Log($"[BossRule] Lava climb: shared by {_climb.Others.Count() + 1}");
    }

    // a state's looks at the hero (the global "Hero") go to another place
    private static void Chase(FsmState state, Transform target) {
        foreach (var action in state.Actions) {
            if (action is GetPosition { gameObject: { OwnerOption: OwnerDefaultOption.SpecifyGameObject, GameObject.Name: "Hero" } owner } get) {
                get.gameObject = new FsmOwnerDefault { OwnerOption = OwnerDefaultOption.SpecifyGameObject, GameObject = new FsmGameObject { Value = target.gameObject } };
                Undo.Add(() => get.gameObject = owner);
            } else if (action is GetYDistance { target: { Name: "Hero" } hero } distance) {
                distance.target = new FsmGameObject { Value = target.gameObject };
                Undo.Add(() => distance.target = hero);
            }
        }
    }

    // the lavas start a moment apart and round differently on the way: a following game's goes to the scene host's height
    private static void KeepLevel() {
        var lava = _lava!.transform;
        if (SceneHost?.Invoke() == true) {
            if (Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + 0.25f;
            Send?.Invoke(new LavaNews { Kind = LavaKind.Height, Y = lava.position.y });
        } else if (_hostAt >= 0f && Time.unscaledTime - _hostAt < 1f && Rising.Contains(_lava.ActiveStateName)) {
            var speed = _lava.GetComponent<Rigidbody2D>() is { } body && body ? body.linearVelocity.y : 0f;
            var off = _hostY + speed * (Time.unscaledTime - _hostAt) - lava.position.y;
            lava.position += new Vector3(0f, off * Mathf.Min(1f, 2f * Time.deltaTime));
        }
    }

    private static void Hold(HeroController hero) {
        _held = true;
        Spectate.Hold(hero, _client!);
        _climb!.Ready(LavaClimbRule.Self);
        Send?.Invoke(new LavaNews { Kind = LavaKind.Ready });
    }

    private static void ComeBack(HeroController hero, Vector3 at) {
        _held = false;
        SpectateCamera.Restore();
        hero.transform.position = new Vector3(at.x, at.y, hero.transform.position.z);
        Spectate.Release(hero, _client!);
        if (PlayerData.instance.health <= 0) hero.AddHealth(1);
        HeroController.instance.StartInvulnerable(hero.INVUL_TIME);
    }

    private static void Restart(HeroController hero, LavaClimbRule climb) {
        Debug.Log("[BossRule] Lava climb: everyone fell, again from the bottom");
        climb.Restart();
        _hostAt = -1f;
        PlayerData.instance.SetHazardRespawn(Bottom, true);
        PlayMakerFSM.BroadcastEvent("LAVA DEATH");       // the bottom's platform gets ready
        ComeBack(hero, Bottom);
        _prey!.position = _eye!.position = Bottom;
        _lava!.SetState("Set Restart Time");             // the lava back under the hero
        PlayMakerFSM.BroadcastEvent("HAZARD RESPAWNED"); // the walls and platforms whole again; the lava waits, then rises
        EventRegister.SendEvent("HAZARD RESPAWNED");
    }

    private static void End() {
        foreach (var undo in Undo) undo();
        Undo.Clear();
        if (_client != null) foreach (var id in Hidden) Spectate.SetShown(_client, id, true);
        Hidden.Clear();
        if (_prey) UnityEngine.Object.Destroy(_prey!.gameObject);
        if (_eye) UnityEngine.Object.Destroy(_eye!.gameObject);
        _climb = null;
        _held = false;
    }
}
