using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GlobalEnums;
using HarmonyLib;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// Watching a listed boss fight after going down, in each player's game: instead of dying, the player watches a
/// friend until the fight is won (back next to a friend, full health, rosaries kept, no cocoon) or everyone is down
/// (the game's own death after all). The server decides which, from every fighter's down (the last one's too).
/// </summary>
internal sealed class Spectate {
    public static Spectate? Instance { get; private set; }

    /// <summary>
    /// Whether the local player watches a boss fight.
    /// </summary>
    public static bool Watching => Instance?._watching ?? false;

    /// <summary>
    /// (coop) Whether a boss fight is on in this room (a friend's talk then goes to the chat, not over the fight).
    /// </summary>
    public static bool FightOnIn(string scene) => Instance?._scene == scene;

    /// <summary>(Rebind) Whether a player (by id) watches this game's boss fight.</summary>
    public static bool IsWatching(ushort id) => Instance?._watchers.Contains(id) == true;

    /// <summary>(0.3.54) Whether the fight in this room was on already when this game's player came in.</summary>
    public static bool CameLate { get; private set; }

    private static bool _bypass;

    /// <summary>
    /// Whether this game is on its way to the main menu: the player's Quit to Menu, or SSMP after a lost connection.
    /// Set by a prefix on both games' ReturnToMainMenu, cleared on the next connect.
    /// </summary>
    public static bool Leaving;

    private readonly IClientManager _client;
    private readonly IReadOnlyList<BossEntry> _bosses;
    private readonly Action<string> _sendDowned;
    private readonly Action<string> _sendDefeated;
    private string? _scene;
    private List<string> _flags = new();
    private HashSet<string> _beaten = new();
    /// <summary>(coop) A fight whose win sets no save flag: its end (BossWon), until reached.</summary>
    private BossWon? _won;
    private ushort _self;
    private HashSet<ushort> _fighters = new();
    private readonly HashSet<ushort> _watchers = new();
    private bool _watching;
    private bool _leftWhileWatching;
    private Vector3 _deathPosition;

    public Spectate(IClientManager client, IReadOnlyList<BossEntry> bosses, Action<string> sendDowned, Action<string> sendDefeated) {
        _client = client;
        _bosses = bosses;
        _sendDowned = sendDowned;
        _sendDefeated = sendDefeated;
        Instance = this;
    }

    /// <returns>Whether this game learns of the fight now, not only of someone who came into it late.</returns>
    public bool OnFightStarted(FightStarted packet) {
        if (packet.Late && _scene == packet.Scene) {
            _fighters.UnionWith(packet.Fighters);
            return false;
        }

        _scene = packet.Scene;
        // Any of the room's boss flags turning true is the win, should the scene host have held another entry's start
        _flags = _bosses.Where(e => e.Scene == packet.Scene).Select(e => e.Flag).Append(packet.Flag).Distinct().ToList();
        _beaten = new HashSet<string>(_flags.Where(Beaten));
        _won = _bosses.FirstOrDefault(e => e.Scene == packet.Scene && e.Flag == packet.Flag)?.Won;
        _self = packet.Self;
        CameLate = packet.Late;
        _fighters = new HashSet<ushort>(packet.Fighters);
        _watchers.Clear();
        Rebind.Instance?.FightStarted();
        Debug.Log($"[BossRule] The fight in {packet.Scene} is on: {_fighters.Count} fighting{(packet.Late ? ", before this player came" : "")}");
        return true;
    }

    public void OnOutcome(Outcome packet) {
        if (packet.Scene != _scene) return;

        var kind = (OutcomeKind) packet.Kind;
        if (kind == OutcomeKind.Watch) {
            foreach (var id in packet.Players) {
                _watchers.Add(id);
                if (id != _self) SetShown(_client, id, false);
            }

            return;
        }

        // Won or wiped: the fight is over, for a watcher the outcome does not name too (its down came too late)
        foreach (var id in _watchers.Where(id => id != _self)) SetShown(_client, id, true);
        var action = OutcomeRule.ForLocal(_watching, kind);
        End();
        // (Rebind) a won fight brings a downed player back as it brings a watcher back
        if (kind == OutcomeKind.Won && Rebind.IsDown) Rebind.Instance!.RiseForWin();
        if (action == ReturnAction.ComeBack) ComeBack();
        else if (action == ReturnAction.DieAfterAll) DieAfterAll();
    }

    /// <summary>
    /// The connection ended: a watcher, now alone, dies the normal way, unless the game is leaving for the main menu.
    /// SSMP ends the connection as a quit starts, before the game's own menu call, so this is decided on the next
    /// frame; a death started now would turn pause off, and the game would cancel the quit.
    /// </summary>
    public void OnDisconnect() {
        var watching = _watching;
        End();
        if (watching) _leftWhileWatching = true;
    }

    /// <summary>(Rebind) Another player left the room or the session: no longer watching this room's fight.</summary>
    public void Forget(ushort id) {
        if (_watchers.Remove(id)) SetShown(_client, id, true);
    }

    /// <summary>The local player changed scenes: fight tracking from the previous room no longer applies.</summary>
    public void OnSceneChanged(string scene) {
        CameLate = false;
        if (_scene == null || _scene == scene) return;
        foreach (var id in _watchers.Where(id => id != _self).ToList()) SetShown(_client, id, true);
        var wasWatching = _watching;
        End();
        if (wasWatching) StopWatching();
    }

    public static void LeavingPrefix() => Leaving = true;

    /// <summary>
    /// Once per frame: report the boss beaten when its flag turns true in this game (the server keeps the first
    /// report), and keep the camera on a friend who still fights.
    /// </summary>
    public void Tick() {
        if (_leftWhileWatching) {
            _leftWhileWatching = false;
            if (Leaving || HeroController.SilentInstance == null) {
                StopWatching();
            } else {
                DieAfterAll();
            }
        }

        if (_scene == null) return;

        foreach (var flag in _flags.Where(f => !_beaten.Contains(f) && Beaten(f)).ToList()) {
            _beaten.Add(flag);
            _sendDefeated(_scene);
        }

        if (_watching) SpectateCamera.Follow(FriendInFight());
    }

    /// <summary>
    /// Prefix on <c>FsmState.OnEnter</c>: (coop) a fight whose win sets no save flag is won as its end FSM enters one of
    /// its end states in this game, on the original or on SSMP's copy of it (which follows the scene host's). A hook, not
    /// a look each frame: a boss can leave its end state, or be destroyed, in the frame it got there.
    /// </summary>
    public static void EnterPrefix(HutongGames.PlayMaker.FsmState __instance) {
        if (Instance is not { _won: { } won, _scene: { } scene } spectate || !won.States.Contains(__instance.Name) ||
            __instance.Fsm?.Name != won.Fsm || __instance.Fsm.GameObject is not { } owner || !owner) {
            return;
        }

        var original = SSMP.Game.Client.Entity.Entity.OriginalOf(owner) ?? owner;
        if (!original || !SceneObjects.Is(original, won.Object)) return;
        spectate._won = null;
        Debug.Log($"[BossRule] {won.Object} reached {__instance.Name}: the fight in {scene} is won");
        spectate._sendDefeated(scene);
    }

    private static bool Beaten(string flag) => PlayerData.instance != null && PlayerData.instance.GetBool(flag);

    private void End() {
        _scene = null;
        _won = null;
        _fighters.Clear();
        _watchers.Clear();
    }

    /// <summary>
    /// Prefix on <c>HeroController.Die(bool nonLethal, bool frostDeath)</c>: a fighter who goes down while a friend
    /// still fights watches instead.
    /// </summary>
    public static bool DiePrefix(HeroController __instance, bool nonLethal, ref IEnumerator __result) {
        if (_bypass) {
            _bypass = false;
            return true;
        }

        // While watching, the game can call its death again (damage ticks such as acid or frost): nothing happens
        if (Instance?._watching == true) {
            __result = Nothing();
            return false;
        }

        // (0.3.47) in the lava climb a friend who makes it up brings this player along
        if (LavaClimb.TakesDeath(__instance, nonLethal)) {
            __result = Nothing();
            return false;
        }

        // (Rebind) a friend up in the room can free this player: down in their cocoon, not dead yet
        if (Rebind.TakesDeath(__instance, nonLethal)) {
            __result = Nothing();
            return false;
        }

        var s = Instance;
        if (s?._scene == null || nonLethal || !s._fighters.Contains(s._self) ||
            GameManager.instance == null || GameManager.instance.sceneName != s._scene) {
            return true;
        }

        // The server needs every fighter's down, the last one's too, to tell a wipe from a watch
        s._sendDowned(s._scene);
        var friendUp = s._fighters.Any(id => id != s._self && !s._watchers.Contains(id) && s._client.TryGetPlayer(id, out _));
        if (!friendUp) return true;

        s.StartWatching(__instance);
        __result = Nothing();
        return false;
    }

    private static IEnumerator Nothing() {
        yield break;
    }

    /// <summary>
    /// (0.3.53) Prefix on <c>HeroController.DoSpecialDamage</c> (the sea's salt, frost, burns), which asks nobody whether
    /// the hero is out of play: a downed player still in the salt was killed again every frame until a friend came, with the
    /// sound of a hit each time, and each was told to the others as a death. The friend's game stood still from it.
    /// </summary>
    public static bool SpecialDamagePrefix() => !(Watching || Rebind.IsDown || LavaClimb.IsOut);

    private void StartWatching(HeroController hero) {
        _watching = true;
        _watchers.Add(_self);
        _deathPosition = hero.transform.position;
        Hold(hero, _client);
        SpectateCamera.Follow(FriendInFight());
        Debug.Log("[BossRule] Down in a boss fight: watching");
    }

    private void ComeBack() {
        var hero = HeroController.instance;
        var friend = FriendInFight() ?? AnyFriend();
        hero.transform.position = friend != null ? friend.position + Vector3.right : _deathPosition;
        Recover(hero);
        hero.RefillHealthToMax();
        Debug.Log("[BossRule] The boss was beaten: back in");
    }

    private void DieAfterAll() {
        var hero = HeroController.SilentInstance;
        if (hero == null) {
            StopWatching();
            return;
        }

        hero.transform.position = _deathPosition;
        Recover(hero);
        _bypass = true;
        hero.StartCoroutine(Rebind.DieCall(hero));
        Debug.Log("[BossRule] Everyone is down: a normal death");
    }

    /// <summary>
    /// Leaving the game while watching: no death on the way out, just the hero back to normal (if still there).
    /// </summary>
    private void StopWatching() {
        var hero = HeroController.SilentInstance;
        if (hero != null) {
            Recover(hero);
        } else {
            _watching = false;
            SpectateCamera.Restore();
            HeroBox.Inactive = false;
            _client.SetLocalPlayerTargetable(true);
        }

        Debug.Log("[BossRule] Left the game while watching: no death");
    }

    private void Recover(HeroController hero) {
        _watching = false;
        SpectateCamera.Restore();
        Release(hero, _client);
    }

    /// <summary>
    /// The hero out of play where it stands (a watcher, or a downed player in their cocoon): no damage, no control, no
    /// gravity, no hit box, not drawn, not targeted by enemies.
    /// </summary>
    internal static void Hold(HeroController hero, IClientManager client) {
        hero.SetDamageMode(DamageMode.NO_DAMAGE);
        hero.RelinquishControl();
        hero.AffectedByGravity(false);
        hero.Body.linearVelocity = Vector2.zero;
        hero.Body.bodyType = RigidbodyType2D.Kinematic;
        HeroBox.Inactive = true;
        ShowHero(hero, false);
        client.SetLocalPlayerTargetable(false);
    }

    /// <summary>The hero back in play after <see cref="Hold"/>.</summary>
    internal static void Release(HeroController hero, IClientManager client) {
        hero.saltAmount = 0f; // (0.3.53) full of salt they died again at once
        hero.Body.bodyType = RigidbodyType2D.Dynamic;
        hero.AffectedByGravity(true);
        HeroBox.Inactive = false;
        ShowHero(hero, true);
        hero.SetDamageMode(DamageMode.FULL_DAMAGE);
        hero.RegainControl();
        client.SetLocalPlayerTargetable(true);
    }

    internal static void ShowHero(HeroController hero, bool shown) {
        foreach (var renderer in hero.GetComponents<MeshRenderer>()) renderer.enabled = shown;
    }

    /// <summary>
    /// Hide or show another player's Hornet, name included.
    /// </summary>
    internal static void SetShown(IClientManager client, ushort id, bool shown) {
        if (!client.TryGetPlayer(id, out var player) || player == null) return;

        var root = player.PlayerContainer != null ? player.PlayerContainer : player.PlayerObject;
        if (root == null) return;

        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) renderer.enabled = shown;
    }

    /// <summary>
    /// A friend in this room who is still fighting: the one to watch.
    /// </summary>
    private Transform? FriendInFight() =>
        _client.Players.Where(p => p.Id != _self && _fighters.Contains(p.Id) && !_watchers.Contains(p.Id) && p.PlayerObject != null)
            .Select(p => p.PlayerObject!.transform).FirstOrDefault();

    private Transform? AnyFriend() =>
        _client.Players.Where(p => p.PlayerObject != null).Select(p => p.PlayerObject!.transform).FirstOrDefault();
}
