using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SSMP.Util;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (coop) A wave arena (a BattleScene) starts and moves on to each wave
/// in every game in its room as it does in the game that runs the room. Each game ran its own: in a game that does not
/// run the room the arena started only as its own hero walked in, so with the friend outside or late its gates never
/// shut there, and its waves counted SSMP's hidden originals of the enemies, so they stopped (Bone_01's waves 3 and 4,
/// Dock_08's 6 and 7, Room_Forge's 5, both ways round; the Act 1 sweep's arena rows, 0.3.21 Part C). The scene host's
/// game sends each arena's start and each wave as it starts (and the wave it is on every second while it runs, for a
/// player who comes into the room later); a following game starts its own arena when its hero reaches the trigger and each
/// wave the host's reached, and its own count no longer moves its waves on. Its end stays ArenaWins'. A boss's own arena
/// (ArenaWins.IsBossArena) starts by StartGate and ends with its boss; only its waves are followed here (until 0.3.46
/// no arena in a boss's room was: the Coral Tower's 56 waves, the Crawfather's court, the Swamp Shaman, Broodmother).
/// </summary>
internal static class ArenaWaves {
    /// <summary>A follow message's state that is an arena's wave: "Arena Wave: ", the arena's path, "|", the wave.</summary>
    public const string Prefix = "Arena Wave: ";

    /// <summary>(0.3.46) A follow message's state that is an arena a player who does not run the room started: "Arena Start: "
    /// and its path. The scene host's game runs its waves from then on, wherever its own hero is in the room.</summary>
    public const string StartPrefix = "Arena Start: ";

    /// <summary>(0.3.46) The arenas that run here with this hero outside: their gates and camera lock
    /// (LockInBattle) wait for the hero to walk in, who would be shut out of the fight otherwise.</summary>
    private static readonly HashSet<BattleScene> Open = [];
    private static bool _leaveOpen, _byFriend, _locking;

    private static bool Online => ArenaWins.SceneHost?.Invoke() == true || ArenaWins.NotSceneHost?.Invoke() == true;

    /// <summary>Whether the room fights in this arena: here, or in the scene host's game by its word.</summary>
    public static bool RunsInRoom(BattleScene battle) =>
        StartGate.BattleStarted(battle) || HostWave.ContainsKey(PathOf(battle.transform));

    /// <summary>Prefix on <c>BattleScene.LockInBattle</c>.</summary>
    public static bool LockInPrefix(BattleScene __instance) {
        if (_leaveOpen) return false;
        // the chef's gong shuts the gates seconds before the fight starts, on whoever is still outside, and the start
        // waited for them: the start shuts them
        if (_locking || !Online || StartGate.BattleStarted(__instance) || StartGate.BattleCompleted(__instance)) return true;
        Debug.Log($"[BossRule] The gates of {PathOf(__instance.transform)} wait for its start");
        return false;
    }

    private static readonly MethodInfo StartWave = AccessTools.Method(typeof(BattleScene), "StartWave");

    /// <summary>The scene host's wave of each arena in this room (a following game).</summary>
    private static readonly Dictionary<string, int> HostWave = new();

    // A fresh BattleScene can reuse the same path after a retry in the same room.
    private sealed class Progress {
        public int Kicked = -1;
        public int Activated = -1;
        public BattleWave? Pending;
        public bool NeedsReconcile;
        public float ClearSince = -1f;
        public bool Resumed;
    }

    private static readonly ConditionalWeakTable<BattleScene, Progress> Local = new();

    internal static object? WaveStatus(BattleScene battle) =>
        Local.TryGetValue(battle, out var progress)
            ? new { requested = progress.Kicked, activated = progress.Activated, pending = progress.Pending != null }
            : null;

    private sealed class Spawn {
        public Vector3? LocalPosition;
        public float? OutsideSince;
        public float? WaitingSince;
        public string? WaitingState;
        public bool Retried;
        public EntryWait? Entry;
    }

    private static readonly ConditionalWeakTable<BattleScene, Dictionary<Transform, Spawn>> Spawns = new();

    // TagDamager (a poison cloud) bypasses HealthManager.Hit, which already turns hits on a queued crew member away.
    public static bool AllowCrewTag(Collider2D __0) {
        if (GameManager.SilentInstance?.sceneName != ArenaWave.CrewRoom || __0 == null ||
            (ArenaWins.NotSceneHost?.Invoke() != true && ArenaWins.SceneHost?.Invoke() != true)) return true;
        var enemy = __0.GetComponentInParent<HealthManager>();
        return enemy == null || !SSMP.Game.Client.Entity.Entity.WaitingForCrewWave(enemy.gameObject);
    }

    // Capture the authored positions before combat, including the children of later, inactive waves.
    public static void RememberSpawns(BattleScene __instance) {
        var positions = Spawns.GetOrCreateValue(__instance);
        foreach (var wave in __instance.waves) {
            if (wave == null) continue;
            foreach (Transform child in wave.transform) {
                if (child.TryGetComponent<HealthManager>(out _))
                    positions[child] = new Spawn { LocalPosition = child.localPosition };
            }
        }
    }

    private static void ResolveEscapedEnemy(BattleScene battle) {
        var game = GameManager.SilentInstance;
        if (game == null || (game.sceneName != battle.gameObject.scene.name &&
            (game.tilemap == null || game.tilemap.gameObject.scene != battle.gameObject.scene))) return;
        var hero = HeroController.SilentInstance;
        var positions = Spawns.GetOrCreateValue(battle);
        for (int i = 0; i <= battle.currentWave && i < battle.waves.Count; i++) {
            var wave = battle.waves[i];
            if (wave == null) continue;
            foreach (Transform child in wave.transform) {
                if (!positions.TryGetValue(child, out var spawn)) {
                    if (!child.TryGetComponent<HealthManager>(out _)) continue;
                    positions[child] = spawn = new Spawn();
                }
                // An authority handoff can leave a wave member without its original spawn record.
                // Compare it with the player in the arena using a larger margin in that case.
                if (!spawn.LocalPosition.HasValue && !hero) continue;
                var origin = spawn.LocalPosition is { } local ? wave.transform.TransformPoint(local) : hero!.transform.position;
                var delta = child.position - origin;
                bool outside = child.gameObject.activeInHierarchy &&
                    ArenaWave.EscapedInRoom(delta.x, delta.y, game.sceneWidth, game.sceneHeight,
                        spawn.LocalPosition.HasValue);
                if (outside && Time.time - (spawn.OutsideSince ??= Time.time) >= ArenaWave.EscapedAfter && child.TryGetComponent<HealthManager>(out var enemy) && enemy.hp > 0) {
                    // Die can remove the wave child and start the next wave synchronously.
                    // Finish this scan before touching the changed wave hierarchy again.
                    spawn.OutsideSince = null;
                    Debug.Log($"[BossRule] Resolving escaped arena enemy through normal death: {PathOf(child)} " +
                              $"({delta.x:0},{delta.y:0} from its start, room {game.sceneWidth:0}x{game.sceneHeight:0})");
                    enemy.Die(null, AttackTypes.Generic, true);
                    return;
                }
                if (!outside) spawn.OutsideSince = null;
            }
        }
    }

    private static string? _room;
    private static float _nextSend, _nextLook;

    private static BattleScene[] _battles = [];
    private static string? _battlesRoom;
    private static float _nextBattles;

    /// <summary>
    /// (0.3.51) The room's arenas for the looks that come several times a second: searched for once a second and as the room
    /// changes, since each search goes through the whole room (3 ms: a stutter 7 times a second in a following game).
    /// </summary>
    internal static BattleScene[] Battles(string room) {
        if (room != _battlesRoom || Time.unscaledTime >= _nextBattles || _battles.Any(b => b == null)) {
            _battlesRoom = room;
            _nextBattles = Time.unscaledTime + 1f;
            _battles = Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None);
        }

        return _battles;
    }

    // an arena may wait for its taken-over wave (Progress.NeedsReconcile): the room is searched for it only then. Searched
    // every frame, it took two thirds of a hosting game's frame (issue #21)
    private static bool _reconcileDue;

    /// <summary>Record the guest's start during the intro. Only announce a host start once the game accepts it.</summary>
    public static bool StartBattlePrefix(BattleScene __instance) {
        if (Open.Contains(__instance)) return false; // it runs already: Tick locks this hero in
        var room = GameManager.SilentInstance?.sceneName;
        if (room != null && !_byFriend && !RunsInRoom(__instance) && !StartGate.BattleCompleted(__instance) &&
            !ArenaWins.IsBossArena(room, __instance) && !ArenaHold.MayStart(__instance)) return false;
        if (room != null && ArenaWins.NotSceneHost?.Invoke() == true && Follows() && !StartGate.BattleCompleted(__instance)) {
            NewRoom(room);
            var progress = Local.GetOrCreateValue(__instance);
            if (progress.Kicked < 0) progress.Kicked = 0;
            if (!StartGate.BattleStarted(__instance) && !HostWave.ContainsKey(PathOf(__instance.transform)) &&
                !ArenaWins.IsBossArena(room, __instance))
                Tell(room, StartPrefix + PathOf(__instance.transform));
        }

        // whatever set it off, a start while this hero is outside would shut them out (the game's alert ranges see a
        // friend's hero too: Bone_18's pilgrim)
        _leaveOpen = room != null && Online && !StartGate.BattleStarted(__instance) &&
                     !StartGate.BattleCompleted(__instance) && !LocalHeroIn(__instance);
        _locking = true;

        // StartGate may still defer a boss's start: its first wave announces it. Any other arena's goes out now, so the
        // followers' gates close and their start delay runs with this game's.
        if (room == null || ArenaWins.IsBossArena(room, __instance)) _nextSend = 0;
        else SendWave(__instance, 0);
        return true;
    }

    /// <summary>Postfix on <c>BattleScene.StartBattle</c>: the gates wait for this hero.</summary>
    public static void StartBattlePostfix(BattleScene __instance, bool __runOriginal) {
        var open = _leaveOpen && __runOriginal;
        _leaveOpen = _locking = false;
        if (!open) return;
        Open.Add(__instance);
        SetTriggers(__instance, true); // the start turned them off; they tell when the hero is in
        Debug.Log($"[BossRule] The arena {PathOf(__instance.transform)} runs with its gates open: this hero is outside");
    }

    /// <summary>A friend's hero started the arena at path: the scene host's game starts its own.</summary>
    public static void StartedByFriend(string room, string path) {
        if (GameManager.SilentInstance?.sceneName != room || ArenaWins.SceneHost?.Invoke() != true) return;
        foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
            if (!battle.isActiveAndEnabled || PathOf(battle.transform) != path || Open.Contains(battle) ||
                StartGate.BattleStarted(battle) || StartGate.BattleCompleted(battle) || ArenaWins.IsBossArena(room, battle)) continue;
            _byFriend = true;
            Debug.Log($"[BossRule] The arena {path} was started by a friend");
            try {
                battle.StartBattle();
            } finally {
                _byFriend = false;
            }
            return;
        }
    }

    private static void LockLateHeroes() {
        if (Open.Count == 0) return;
        Open.RemoveWhere(b => b == null || StartGate.BattleCompleted(b));
        foreach (var battle in Open.Where(LocalHeroIn).ToArray()) {
            Open.Remove(battle);
            SetTriggers(battle, false);
            _locking = true;
            battle.LockInBattle();
            _locking = false;
            Debug.Log($"[BossRule] The arena {PathOf(battle.transform)}: this hero is in, its gates shut");
        }
    }

    private static void SetTriggers(BattleScene battle, bool on) {
        if (battle.GetComponent<BoxCollider2D>() is { } box && box) box.enabled = on;
        if (battle.GetComponent<PolygonCollider2D>() is { } polygon && polygon) polygon.enabled = on;
    }

    /// <summary>Prefix on <c>BattleScene.StartWave</c>: the scene host's game sends each wave as it starts.</summary>
    public static void StartWavePrefix(BattleScene __instance, int waveNumber) {
        // (0.3.21, print only: arena_waves' lag failure) what started each wave, in either game; StartWave is a
        // coroutine, so this runs as it is made, before its start delay sets currentWave
        var from = new System.Diagnostics.StackTrace(1, false).GetFrames()?.Skip(1).Take(5)
            .Select(f => f.GetMethod()?.Name).Where(n => n != null);
        Debug.Log($"[BossRule] Arena wave made: {PathOf(__instance.transform)} {waveNumber} (current {__instance.currentWave}, " +
                  $"from {string.Join(" < ", from ?? Enumerable.Empty<string?>())})");
        // currentWave is still zero during the first delay, and holds the previous index on later delays.
        if (waveNumber >= 0 && waveNumber < __instance.waves.Count) {
            var progress = Local.GetOrCreateValue(__instance);
            if (waveNumber == 0) {
                progress.Activated = -1;
                progress.ClearSince = -1f;
            }
            progress.Kicked = waveNumber;
            progress.Pending = __instance.waves[waveNumber];
        }
        // Made now, before its start delay, so a follower's own delay runs beside this one (up to 3 s, else waited twice).
        // The crew's hits go by the wave that is on (CrewCombatComponent): Tick announces that one after WaveStarted.
        if (GameManager.SilentInstance?.sceneName != ArenaWave.CrewRoom) SendWave(__instance, waveNumber);
    }

    public static void WaveStartedPostfix(BattleWave __instance, BattleScene ___battleScene) {
        if (___battleScene != null && Local.TryGetValue(___battleScene, out var progress) &&
            progress.Pending == __instance) {
            progress.Pending = null;
            progress.Activated = progress.Kicked;
            _nextSend = 0;
            if (Spawns.TryGetValue(___battleScene, out var spawns)) {
                foreach (Transform child in __instance.transform) {
                    if (!spawns.TryGetValue(child, out var spawn)) continue;
                    spawn.Entry = null;
                    spawn.WaitingSince = null;
                    spawn.OutsideSince = null;
                    spawn.Retried = false;
                }
            }
        }
    }

    /// <summary>
    /// Prefix on <c>BattleScene.WaveEnd</c>: in a following game the arena's own count does not move its waves on (it
    /// counts SSMP's hidden originals); the scene host's waves do.
    /// </summary>
    public static bool WaveEndPrefix(BattleScene __instance) =>
        !Following(__instance) && !(Local.TryGetValue(__instance, out var progress) && progress.Pending != null);

    // A follower can start the wave with hidden originals. On promotion the
    // incoming snapshot still has the enemies waiting for their entry signal.
    // Replay only the missed event, never WaveStarted (it increments the count).
    private static void WakeWaitingEntries(BattleScene battle, string room) {
        if (!Local.TryGetValue(battle, out var progress) ||
            !ArenaWave.CanRetryEntry(battle.currentWave, progress.Activated, progress.Pending != null,
                battle.currentEnemies, battle.waves.Count)) return;
        var spawns = Spawns.GetOrCreateValue(battle);
        for (int i = 0; i <= battle.currentWave; i++) {
            var wave = battle.waves[i];
            if (wave == null) continue;
            foreach (Transform child in wave.transform) {
                if (!child.gameObject.activeInHierarchy || !child.TryGetComponent<HealthManager>(out var hm) ||
                    hm.isDead || hm.hp <= 0) continue;
                if (!spawns.TryGetValue(child, out var spawn)) spawns[child] = spawn = new Spawn();
                var renderer = child.GetComponentInChildren<tk2dSpriteAnimator>(true)?.GetComponent<Renderer>();
                if (renderer == null) continue;
                var wait = spawn.Entry ??= new EntryWait();
                if (renderer.enabled) {
                    wait.Retry(null, true, Time.time);
                    continue;
                }

                // Only a local transition out of the current state proves that an
                // unfamiliar enemy is listening. Global transitions can restart AI.
                var known = room == CrewWave.Armada && battle.name == "Battle Scene B" && battle.waves.Count == 4;
                var control = child.GetComponents<PlayMakerFSM>().FirstOrDefault(f =>
                    f.isActiveAndEnabled && f.FsmName == "Control" &&
                    ((known && CrewWave.ArmadaEntry(child.name, f.ActiveStateName)) ||
                     f.Fsm.ActiveState?.Transitions?.Any(t =>
                         ArenaWave.EntryTransition(f.ActiveStateName, t.EventName, t.ToState)) == true));
                if (!wait.Retry(control?.ActiveStateName, false, Time.time) || control == null) continue;
                Debug.Log($"[BossRule] Retrying BATTLE START for {PathOf(child)} in {control.ActiveStateName}");
                if (known && CrewWave.ArmadaEntry(child.name, control.ActiveStateName))
                    FSMUtility.SendEventToGameObject(child.gameObject, "BATTLE START", false);
                else control.SendEvent("BATTLE START");
                return; // An entry can reparent the enemy during iteration.
            }
        }
    }

    // A takeover can miss the single BATTLE START sent by BattleWave.WaveStarted.
    // Retry it once on the original Control FSM, never on a clone or a future wave.
    private static void WakeCrew(BattleScene battle) {
        if (battle.waves.Count != 4 || battle.currentWave < 1 || battle.currentWave >= 4 ||
            !Spawns.TryGetValue(battle, out var spawns)) return;
        for (var i = 1; i <= battle.currentWave; i++) {
            var wave = battle.waves[i];
            if (wave == null) continue;
            foreach (Transform child in wave.transform) {
                if (!spawns.TryGetValue(child, out var spawn) || spawn.Retried ||
                    !child.gameObject.activeInHierarchy || !child.TryGetComponent<HealthManager>(out var hm) ||
                    hm.hp <= 0 || hm.isDead) continue;
                var control = child.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
                if (control == null || !control.isActiveAndEnabled) continue;
                var state = control.ActiveStateName;
                var standby = ArenaWave.CrewStandby(child.name, state);
                if (standby == null && !ArenaWave.MissedCrewStart(child.name, state)) {
                    spawn.WaitingSince = null;
                    continue;
                }
                if (spawn.WaitingState != state || !spawn.WaitingSince.HasValue) {
                    spawn.WaitingState = state;
                    spawn.WaitingSince = Time.time;
                    continue;
                }
                if (Time.time - spawn.WaitingSince.Value < 3f) continue;
                spawn.Retried = true;
                // Only the setup states seen stuck after host migration. Return to the
                // corresponding native waiting state seen in the healthy first wave.
                if (standby != null) {
                    if (!control.FsmStates.Any(s => s.Name == standby)) continue;
                    control.SetStateAsUpdate(standby);
                    if (control == null || control.ActiveStateName != standby) return;
                }
                Debug.Log($"[BossRule] Retrying BATTLE START for {child.name} in {control.ActiveStateName}");
                control.SendEvent("BATTLE START");
                return;
            }
        }
    }

    // After the last player holding the room dies the new runner can retain the boss
    // but restart the arena at zero. Only resume a final wave witnessed in this battle.
    private static bool ResumeCrew(BattleScene battle) {
        var progress = Local.GetOrCreateValue(battle);
        var waves = battle.waves;
        if (progress.Resumed || waves.Count != 4 || battle.currentWave >= 3 || waves.Any(w => w == null) ||
            !CrewCombatComponent.SawFinal(battle)) return false;
        var final = waves[3].transform;
        var boss = final.Find("Bay Pirate Hulk Kelp Variant");
        bool resting = boss != null && boss.gameObject.activeInHierarchy &&
            boss.TryGetComponent<HealthManager>(out var hp) && hp.hp > 0 && !hp.isDead &&
            boss.GetComponents<PlayMakerFSM>().Any(f => f.FsmName == "Control" && f.ActiveStateName == "Kelp Rest");
        bool earlierAlive = false;
        for (var i = 0; i < 3; i++) {
            foreach (Transform child in waves[i].transform) {
                if (child.gameObject.activeInHierarchy) earlierAlive = true;
            }
        }
        if (earlierAlive || !resting || progress.Pending != null) progress.ClearSince = -1f;
        else if (progress.ClearSince < 0) progress.ClearSince = Time.time;
        if (!ArenaWave.ResumeCrew(battle.currentWave, waves.Count, true, progress.Pending != null,
                earlierAlive, resting, Time.time - progress.ClearSince)) return false;

        // Reuse the game's own final wave activation and existing boss HP.
        progress.Resumed = true;
        battle.currentEnemies = 0;
        battle.StartCoroutine((IEnumerator) StartWave.Invoke(battle, [3]));
        Debug.Log("[BossRule] Resuming crew final wave after room transfer");
        return true;
    }

    /// <summary>
    /// (coop) This game just became the scene host: reconcile running BattleScenes after dead wave copies' originals
    /// were retired, advancing or ending any wave whose completion was blocked while following.
    /// </summary>
    public static void OnSceneHostChanged(bool sceneHost) {
        if (!sceneHost) return;
        foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
            ReconcileBattle(battle);
        }
    }

    private static void ReconcileBattle(BattleScene battle) {
        var progress = Local.GetOrCreateValue(battle);
        var started = StartGate.BattleStarted(battle);
        var completed = StartGate.BattleCompleted(battle);
        var live = CountWaveEnemies(battle);
        var action = ArenaWave.ForTakeover(
            battle.isActiveAndEnabled,
            started,
            completed,
            progress.Pending != null,
            live,
            battle.enemiesToNext);
        if (action == TakeoverWaveAction.WaitStartDelay) {
            progress.NeedsReconcile = _reconcileDue = true;
            return;
        }

        progress.NeedsReconcile = false;
        if (action == TakeoverWaveAction.None) return;

        battle.currentEnemies = live;
        if (action == TakeoverWaveAction.EndWave) {
            Debug.Log($"[BossRule] Arena {PathOf(battle.transform)} advancing after scene-host takeover " +
                      $"(wave {battle.currentWave}, live {live} <= {battle.enemiesToNext})");
            battle.WaveEnd();
        }
    }

    private static int CountWaveEnemies(BattleScene battle) {
        var count = 0;
        for (var i = 0; i <= battle.currentWave && i < battle.waves.Count; i++) {
            var wave = battle.waves[i];
            if (wave != null) count += wave.transform.childCount;
        }

        return count;
    }

    /// <summary>The scene host's arena at path in room started that wave: this game's follows at the next look.</summary>
    public static void Received(string room, string text) {
        if (ArenaWave.Parse(text) is not var (path, wave) || wave < 0) return;
        NewRoom(room);
        HostWave.TryGetValue(path, out var had);
        HostWave[path] = ArenaWave.Announced(room, had, wave);
        _nextLook = 0f;
    }

    /// <summary>
    /// Once per frame: the scene host's game sends its running arenas' waves every second; a following game's arenas take
    /// their steps every 0.2 s.
    /// </summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        NewRoom(room);
        if (_reconcileDue && room != null && ArenaWins.SceneHost?.Invoke() == true) {
            _reconcileDue = false;
            foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
                if (!Local.TryGetValue(battle, out var progress) || !progress.NeedsReconcile) continue;
                if (progress.Pending == null) ReconcileBattle(battle); // due again if it still waits
                else _reconcileDue = true;
            }
        }

        if (room == null) return;
        LockLateHeroes();
        if (ArenaWins.SceneHost?.Invoke() == true && Time.unscaledTime >= _nextSend) {
            _nextSend = Time.unscaledTime + 1f;
            foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
                if (battle.isActiveAndEnabled && StartGate.BattleStarted(battle) && !StartGate.BattleCompleted(battle)) {
                    if (room == ArenaWave.CrewRoom) {
                        if (ResumeCrew(battle)) continue;
                        WakeCrew(battle);
                    }
                    else if (!ArenaWins.IsBossArena(room, battle)) {
                        WakeWaitingEntries(battle, room);
                        ResolveEscapedEnemy(battle);
                    }
                    SendWave(battle, battle.currentWave);
                }
            }
        }

        if (ArenaWins.NotSceneHost?.Invoke() != true || Time.unscaledTime < _nextLook || !Follows()) return;
        _nextLook = Time.unscaledTime + 0.2f;
        foreach (var battle in Battles(room)) {
            var path = PathOf(battle.transform);
            if (!battle.isActiveAndEnabled || !HostWave.TryGetValue(path, out var hostWave)) continue;
            // A stale out-of-range maximum would mask every subsequent valid announcement.
            if (hostWave >= battle.waves.Count) {
                HostWave.Remove(path);
                continue;
            }
            if (room == ArenaWave.CrewRoom) CrewCombatComponent.Announce(battle, hostWave);
            var started = StartGate.BattleStarted(battle);
            // A boss's start is StartGate's. Catch up only after it has started locally.
            if (!started && ArenaWins.IsBossArena(room, battle)) continue;
            var progress = Local.GetOrCreateValue(battle);
            var kicked = Math.Max(progress.Kicked, started ? battle.currentWave : -1);
            var step = ArenaWave.For(started, StartGate.BattleCompleted(battle), kicked, hostWave,
                started || kicked >= 0 || LocalHeroCanStart(battle),
                started && ArenaWave.WaitingForActivation(progress.Kicked, progress.Activated, progress.Pending != null),
                battle.waves.Count);
            if (step == WaveStep.Start) {
                battle.StartBattle();
            } else if (step == WaveStep.Wave) {
                // one the room is already past (this hero came in late) takes no start delay: each was waited out again.
                // The delay is read as the coroutine starts.
                var wave = battle.waves[kicked + 1];
                var delay = wave.startDelay;
                if (kicked + 1 < hostWave) wave.startDelay = 0f;
                battle.StartCoroutine((IEnumerator) StartWave.Invoke(battle, [kicked + 1]));
                wave.startDelay = delay;
            }

            if (step != WaveStep.None) Debug.Log($"[BossRule] The arena {path} follows the room's: {step} {progress.Kicked}");
        }
    }

    private static bool LocalHeroIn(BattleScene battle) => LocalHeroCanStart(battle) ||
        HeroController.SilentInstance is { } hero && ArenaHold.Contains(battle, hero.transform.position);

    // Starting a BattleScene closes its gates immediately. Use the same trigger shapes as the vanilla entry check. An
    // arena with no enabled entry trigger (a scripted start) takes up its camera locks' areas, or the whole room.
    private static bool LocalHeroCanStart(BattleScene battle) {
        var hero = HeroController.SilentInstance;
        if (hero == null || !hero.isHeroInPosition) return false;

        var box = battle.GetComponent<BoxCollider2D>();
        var polygon = battle.GetComponent<PolygonCollider2D>();
        bool EnabledTrigger(Collider2D? collider) => collider != null && collider.enabled && collider.isTrigger;
        var hasBox = EnabledTrigger(box);
        var hasPolygon = EnabledTrigger(polygon);
        if (!hasBox && !hasPolygon) return ArenaHold.Contains(battle, hero.transform.position);

        foreach (var collider in hero.GetComponents<Collider2D>()) {
            if (!collider.enabled) continue;
            if (hasBox && box.Distance(collider).isOverlapped ||
                hasPolygon && polygon.Distance(collider).isOverlapped) return true;
        }

        return false;
    }

    /// <summary>
    /// The switch the twin turns off (a skipped bool method returns false): a following game's arena runs on its own, as
    /// before 0.3.21.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    private static bool Following(BattleScene battle) {
        var room = GameManager.SilentInstance?.sceneName;
        return room != null && ArenaWins.NotSceneHost?.Invoke() == true && Follows() && HostWave.TryGetValue(PathOf(battle.transform), out var wave) && wave < battle.waves.Count;
    }

    private static void SendWave(BattleScene battle, int wave) {
        var room = GameManager.SilentInstance?.sceneName;
        if (room == null || ArenaWins.SceneHost?.Invoke() != true) return;
        Tell(room, Prefix + ArenaWave.Message(PathOf(battle.transform), wave));
    }

    private static void Tell(string room, string state) {
        try {
            ArenaWins.Send?.Invoke(room, state);
        } catch (InvalidOperationException e) {
            // SSMP's connection closed before its disconnect reached this frame (as ArenaWins)
            Debug.Log($"[BossRule] An arena's wave was not sent: {e.Message}");
        }
    }

    private static void NewRoom(string? room) {
        if (room != _room) ResetVisit(room);
    }

    internal static void ResetVisit(string? room) {
        _nextLook = _nextSend = 0;
        _room = room;
        HostWave.Clear();
        Open.RemoveWhere(b => b == null);
        // Time spent following another game is not evidence of a local stall.
        foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
            if (!Spawns.TryGetValue(battle, out var spawns)) continue;
            foreach (var spawn in spawns.Values) {
                spawn.Entry = null;
                spawn.WaitingSince = null;
                spawn.OutsideSince = null;
                spawn.Retried = false;
            }
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
