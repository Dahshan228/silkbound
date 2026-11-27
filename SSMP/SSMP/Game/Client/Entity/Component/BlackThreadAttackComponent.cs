using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (Silkbound 0.3.27) A black-threaded enemy's black-thread attack (Act 3's <c>BlackThreadState</c>: the void it spits,
/// Garmond's machine gun) as in the scene host's game. The game runs it from C#, not from the enemy's FSM: a coroutine
/// picks the moment and <c>DoAttack</c> switches on one of the attack objects made at start-up. SSMP replays FSM
/// actions only, so the other players never saw the scene host's attacks, while each copy ran a loop of its own, on its
/// own clock and its own random pick, at its own game's hero. A copy now runs none (<see cref="RunsOwnAttacks"/>): the
/// scene host's attack is sent (which of the enemy's attacks, by its place in the list, and where it sits and faces)
/// and the copy switches on its own object for it the same way; a cancel (a stun, a death) is sent too. The attack
/// object's own FSM then plays in each game.
/// </summary>
internal class BlackThreadAttackComponent : EntityComponent {
    private static readonly AccessTools.FieldRef<BlackThreadState, BlackThreadAttack[]> AttacksOf =
        AccessTools.FieldRefAccess<BlackThreadState, BlackThreadAttack[]>("attacks");

    private static readonly AccessTools.FieldRef<BlackThreadState, Dictionary<BlackThreadAttack, GameObject>> SpawnedOf =
        AccessTools.FieldRefAccess<BlackThreadState, Dictionary<BlackThreadAttack, GameObject>>("spawnedAttackObjs");

    private static readonly AccessTools.FieldRef<BlackThreadState, GameObject?> ActiveOf =
        AccessTools.FieldRefAccess<BlackThreadState, GameObject?>("activeAttack");

    /// <summary>The component of each scene object's BlackThreadState, for the game's own calls.</summary>
    private static readonly Dictionary<BlackThreadState, BlackThreadAttackComponent> ByHost = new();

    /// <summary>The sent "which": no attack, the attack in progress is cancelled.</summary>
    private const byte Cancel = 0;

    private readonly BlackThreadState? _host;
    private readonly BlackThreadState? _client;

    public BlackThreadAttackComponent(NetClient netClient, ushort entityId, HostClientPair<GameObject> gameObject)
        : base(netClient, entityId, gameObject) {
        _host = gameObject.Host.GetComponent<BlackThreadState>();
        _client = gameObject.Client.GetComponent<BlackThreadState>();
        if (_host != null) ByHost[_host] = this;
    }

    private static readonly Action<BlackThreadState> StartAttackTest =
        AccessTools.MethodDelegate<Action<BlackThreadState>>(AccessTools.Method(typeof(BlackThreadState), "StartAttackTest"));

    /// <summary>This game followed the enemy on its copy (InitializeClient) until a takeover.</summary>
    private bool _followed;

    public override void InitializeClient(uint sceneHostEpoch) {
        _followed = true;
    }

    /// <summary>
    /// A takeover (this game followed the enemy and now runs it): SSMP has shown the original again, but the game
    /// restarts its attack loop on <c>OnEnable</c> only for an enemy threaded from the start, so every other enemy here
    /// would never attack again. The game's own StartAttackTest restarts it (it does nothing without a chosen attack).
    /// </summary>
    public override void InitializeHost(uint sceneHostEpoch) {
        if (_followed && _host != null && _host.isActiveAndEnabled) StartAttackTest(_host);
        _followed = false;
    }

    /// <summary>Whether an enemy has black-thread attacks to follow.</summary>
    public static bool Wanted(GameObject host) => host.GetComponent<BlackThreadState>() != null;

    /// <summary>
    /// Whether this BlackThreadState runs its own attack loop (<c>StartAttackTest</c>): not on a copy, which takes the
    /// scene host's attacks. Not inlined: a check's twin switches it on for copies again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool RunsOwnAttacks(BlackThreadState state) => state == null || Entity.OriginalOf(state.gameObject) == null;

    private static readonly AccessTools.FieldRef<BlackThreadState, Vector2> BufferOf =
        AccessTools.FieldRefAccess<BlackThreadState, Vector2>("activityRangeBuffer");

    /// <summary>
    /// After the game's <c>IsInActiveRange</c> (the enemy within this game's camera view, plus its buffer): also true in
    /// the scene host's game while the enemy is that close to another player (a view the same size around them). Its
    /// attack loop waits while not in range, so an enemy on a friend's screen but off the scene host's never attacked.
    /// </summary>
    public static bool InActiveRange(BlackThreadState state, bool inView) {
        if (inView || !AimsAtNearest() || state == null || !ByHost.TryGetValue(state, out var component) ||
            component.IsControlled) {
            return inView;
        }

        var at = state.transform.position;
        var reach = new Vector2(CameraInfoCache.HalfWidth, CameraInfoCache.HalfHeight) + BufferOf(state);
        var hero = HeroController.instance != null ? HeroController.instance.gameObject : null;
        foreach (var player in PlayerTargetRegistry.GetTrackedPlayers()) {
            if (player == hero || player == null) continue;
            var p = player.transform.position;
            if (Mathf.Abs(p.x - at.x) <= reach.x && Mathf.Abs(p.y - at.y) <= reach.y) {
                if (!component._friendInRange) Logger.Info($"(coop) {state.name}: in range of another player ({player.name})");
                component._friendInRange = true;
                return true;
            }
        }

        component._friendInRange = false;
        return false;
    }

    /// <summary>Whether an attack of this BlackThreadState is out (the game's private IsInAttack).</summary>
    public static bool InAttack(BlackThreadState state) => ActiveOf(state) is { } active && active;

    /// <summary>The enemy's attack list as the game uses it: its own, else the game's default set.</summary>
    private static BlackThreadAttack[] Attacks(BlackThreadState state) =>
        AttacksOf(state) is { Length: > 0 } own ? own : GlobalSettings.Effects.BlackThreadAttacksDefault ?? [];

    /// <summary>After the game's <c>DoAttack</c>: the scene host's attack, sent to the copies.</summary>
    public static void Attacked(BlackThreadState state, BlackThreadAttack attack) {
        if (!ByHost.TryGetValue(state, out var component) || component.IsControlled) return;
        if (ActiveOf(state) is not { } active || !active || !active.activeSelf) return;
        var index = Array.IndexOf(Attacks(state), attack);
        if (index < 0 || index >= byte.MaxValue) return;

        var t = active.transform;
        var data = new EntityNetworkData { Type = EntityComponentType.BlackThreadAttack };
        data.Packet.Write((byte) (index + 1));
        foreach (var f in new[] {
                     t.localPosition.x, t.localPosition.y, t.localPosition.z, t.localScale.x, t.localScale.y,
                     t.localScale.z, t.localEulerAngles.z
                 }) {
            data.Packet.Write(f);
        }

        component.SendData(data);
        var at = state.transform.position;
        var aim = Aims.TryGetValue(state, out var target) && target ? Vector2.Distance(target.position, at) : -1f;
        Logger.Info($"(coop) {state.name}: black-thread attack {attack.name} sent; its target {aim:0.0} away, this game's " +
                    $"hero {Vector2.Distance(HeroController.instance.transform.position, at):0.0}");
    }

    /// <summary>After the game's <c>CancelAttack</c> ended an attack in progress: sent to the copies.</summary>
    public static void Cancelled(BlackThreadState state) {
        if (!ByHost.TryGetValue(state, out var component) || component.IsControlled) return;
        var data = new EntityNetworkData { Type = EntityComponentType.BlackThreadAttack };
        data.Packet.Write(Cancel);
        component.SendData(data);
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var which = data.Packet.ReadByte();
        var f = new float[which == Cancel ? 0 : 7];
        for (var i = 0; i < f.Length; i++) f[i] = data.Packet.ReadFloat();
        // a late entrant does not replay an attack long over
        if (!IsControlled || alreadyInSceneUpdate || _client == null) return;

        if (which == Cancel) {
            _client.CancelAttack();
            return;
        }

        var list = Attacks(_client);
        if (which - 1 >= list.Length || list[which - 1] is not { } attack ||
            !SpawnedOf(_client).TryGetValue(attack, out var obj) || !obj) {
            return;
        }

        // as DoAttack places it, with the scene host's facing
        obj.SetActive(false);
        var t = obj.transform;
        t.localPosition = new Vector3(f[0], f[1], f[2]);
        t.localScale = new Vector3(f[3], f[4], f[5]);
        var euler = t.localEulerAngles;
        euler.z = f[6];
        t.localEulerAngles = euler;
        obj.SetActive(true);
        // the copy's own CancelAttack (its death, a cancel sent) switches it off as the game's would
        ActiveOf(_client) = obj;
        Logger.Info($"(coop) {_client.name}: the scene host's black-thread attack {attack.name}");
    }

    /// <summary>The last InActiveRange came from another player's view (logged once each time it starts).</summary>
    private bool _friendInRange;

    /// <summary>Each BlackThreadState's stand-in for the hero (see <see cref="Target"/>).</summary>
    private static readonly Dictionary<BlackThreadState, Transform> Aims = new();

    /// <summary>
    /// What a BlackThreadState's attack test (<c>ThreadAttackTest</c>: in range, in sight) and its attack's facing
    /// (<c>DoAttack</c>) aim at, in place of the game's <c>HeroController.instance.transform</c>: a stand-in that keeps
    /// itself at the nearest player while this game runs the enemy, at this game's hero otherwise (<see cref="Aim"/>).
    /// The game aims at its own hero only, so in the scene host's game an enemy next to a friend never attacked. The
    /// test takes its target once, as it starts at the enemy's threaded set-up (before SSMP has made its entity),
    /// hence a stand-in that moves rather than a player's transform.
    /// </summary>
    public static Transform Target(BlackThreadState state) {
        if (!AimsAtNearest() || state == null) return HeroController.instance.transform;
        if (Aims.TryGetValue(state, out var aim) && aim) return aim;
        var go = new GameObject("Black Thread Target (coop)");
        // in the enemy's own scene, so it lasts as long as the coroutine that holds it (a boss room loads additively)
        if (state.gameObject.scene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, state.gameObject.scene);
        go.AddComponent<Aim>().State = state;
        go.transform.position = HeroController.instance.transform.position;
        Aims[state] = go.transform;
        return go.transform;
    }

    /// <summary>Not inlined: a check's twin aims at the local hero again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool AimsAtNearest() => true;

    /// <summary>A BlackThreadState's stand-in for the hero, moved before the frame's coroutines run.</summary>
    private sealed class Aim : MonoBehaviour {
        public BlackThreadState? State;

        private void Update() {
            if (State == null) {
                // the enemy is gone (destroyed: the reference still keys its entry)
                if (State is not null) Aims.Remove(State);
                Destroy(gameObject);
                return;
            }

            var hero = HeroController.instance != null ? HeroController.instance.transform : null;
            var nearest = ByHost.TryGetValue(State, out var component) && !component.IsControlled
                ? PlayerTargetRegistry.GetNearestPlayer(State.gameObject)
                : null;
            if (nearest != null) transform.position = nearest.transform.position;
            else if (hero != null) transform.position = hero.position;
        }
    }

    /// <summary>
    /// IL for <c>DoAttack</c> and <c>ThreadAttackTest</c>'s MoveNext: each <c>HeroController.instance.transform</c>
    /// becomes <see cref="Target"/> of the BlackThreadState (the coroutine's through its <c>&lt;&gt;4__this</c>).
    /// </summary>
    public static void AimAtTarget(ILContext il) {
        var self = il.Method.DeclaringType.Fields.FirstOrDefault(f => f.Name == "<>4__this");
        var c = new ILCursor(il);
        var replaced = 0;
        while (c.TryGotoNext(MoveType.Before,
                   i => i.MatchCall(typeof(HeroController), "get_instance"),
                   i => i.MatchCallvirt(typeof(UnityEngine.Component), "get_transform"))) {
            c.RemoveRange(2);
            c.Emit(OpCodes.Ldarg_0);
            if (self != null) c.Emit(OpCodes.Ldfld, self);
            c.Emit(OpCodes.Call, typeof(BlackThreadAttackComponent).GetMethod(nameof(Target))!);
            replaced++;
        }

        if (replaced == 0) Logger.Error($"(coop) {il.Method.FullName}: no hero lookup to aim at the nearest player");
        else Logger.Info($"(coop) {il.Method.Name}: {replaced} hero lookups aim at the nearest player");
    }

    public override void Destroy() {
        if (_host != null && ByHost.TryGetValue(_host, out var c) && c == this) ByHost.Remove(_host);
    }
}
