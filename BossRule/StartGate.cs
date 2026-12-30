using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using SSMP.Util;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// Holds a listed boss fight's start in every player's game until every connected player is in the arena: each game
/// runs its own arena (its gates and start ranges are no SSMP entities), so a start held only where the boss runs would
/// let another game's arena start and close its gates in front of a player still on the way. Two Harmony prefixes do
/// the holding: on <c>Fsm.ProcessEvent</c>, which every PlayMaker event an FSM receives goes through, and on
/// <c>BattleScene.StartBattle</c> for wave arenas. With the host's wait rule off it holds nothing. The scene host's game
/// (whose game runs the boss) shows the waiting line, and at the start sets the boss's health and tells the server.
/// </summary>
internal sealed class StartGate {
    /// <summary>
    /// The armed gate, for the prefixes. One room at a time.
    /// </summary>
    public static StartGate? Armed { get; private set; }

    /// <summary>
    /// (coop) Which other players' games have this room's boss (BossReady); the game that runs it holds the start for them.
    /// </summary>
    public static readonly ReadyWait Loaded = new();

    /// <summary>
    /// (coop) From a room's start (or the join) until a gate is armed: the gate to arm and the room's catalog entries.
    /// The look for a start's FSM runs every 0.5 s (BossRuleClientAddon.TryArm); a start that comes first arms the gate
    /// on the spot (<see cref="ArmOnStart"/>).
    /// </summary>
    public static (StartGate Gate, IReadOnlyList<BossEntry> Entries)? Unarmed { get; set; }

    /// <summary>
    /// (coop) A disconnect forgets the room's entries: they stayed, so a start event in the moments before the menu armed
    /// a gate whose wait rule needs the connection. Not inlined: disconnect_start's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ForgetRoom() => Unarmed = null;

    private readonly IClientManager _client;
    private readonly Action<string, string> _sendStatus;
    private readonly Action<BossEntry, ushort[], bool> _fightStarted;
    private BossEntry? _entry;
    private PlayMakerFSM? _fsm;
    private BattleScene? _battle;
    private HashSet<string> _states = new();
    private HashSet<string> _events = new();
    private List<Collider2D> _area = new();
    private string? _pendingEvent;
    private bool _pendingBattle;
    private string _scene = "";
    private string _message = "";
    private (string Message, float At) _due = ("", 0f);   // the line to say, and since when
    private BattleScene? _followedBattle;
    private string _followedScene = "";
    private bool _shutOnward;
    private bool _opened;
    private bool _loadHeld, _loadTold;
    private string? _pendingState;   // the state this room goes to for a start made in a friend's game, once it may
    private float? _askedAt;   // when another player's game said this boss's start went through there
    private readonly Action<BossEntry> _ask;
    private bool _fightOn;   // the server said this fight is on: a game can stay armed through it (Won), with nobody to wait for
    private (string Scene, string Flag)? _followStartPending;

    private bool HasFollowStart => _entry != null && _followStartPending == (_entry.Scene, _entry.Flag);

    /// <param name="client">SSMP's client manager.</param>
    /// <param name="sendStatus">Sends the waiting line for a scene to the server ("" once nobody is missing).</param>
    /// <param name="fightStarted">Called when a fight starts: the entry, the other players in the arena, and whether
    /// the local player is in it.</param>
    /// <param name="ask">Tells the game that runs the boss that its start went through in this one, which does not.</param>
    public StartGate(IClientManager client, Action<string, string> sendStatus, Action<BossEntry, ushort[], bool> fightStarted,
        Action<BossEntry> ask) {
        _ask = ask;
        _client = client;
        _sendStatus = sendStatus;
        _fightStarted = fightStarted;
    }

    public BossEntry? Entry => _entry;

    /// <summary>
    /// Hold this entry's fight start: its FSM events (fsm entries) or its battle (battleScene entries).
    /// </summary>
    public void Arm(BossEntry entry, PlayMakerFSM? fsm, BattleScene? battle) {
        var followStartPending = _followStartPending;
        Disarm();
        if (followStartPending == (entry.Scene, entry.Flag)) {
            _followStartPending = followStartPending;
            _fightOn = true;
        }

        _entry = entry;
        _fsm = fsm;
        _battle = battle;
        _states = new HashSet<string>((entry.Start.State ?? "").Split('|'));
        _events = new HashSet<string>((entry.Start.Event ?? "").Split('|'));
        _area = Presence.AreaColliders(entry);
        _scene = entry.Scene;
        _shutOnward = _opened = false;
        _loadHeld = _loadTold = false;
        Loaded.Restart();
        Armed = this;
        Unarmed = null;
        Debug.Log($"[BossRule] Holding the start of {entry.Boss} ({entry.Flag}) until everyone is in the arena");
    }

    /// <summary>
    /// The fight is on in the scene host's game (the server says so): an arena still waiting here starts too, since its
    /// own start can happen in one game only (a trap bench broken in the host's game, a boss's own FSM starting its
    /// battle). This game holds it as any start until everyone is in.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public void FollowStart(string scene, string flag) {
        if (_client.IsSceneHost) return;
        if (_entry == null) {
            // Loading the boss can take longer than receiving the host's start packet.
            if (Unarmed is { } unarmed && unarmed.Gate == this &&
                unarmed.Entries.Any(entry => entry.Scene == scene && entry.Flag == flag)) {
                _followStartPending = (scene, flag);
            }
            return;
        }

        if (_entry.Scene != scene || _entry.Flag != flag) return;
        _fightOn = true;
        _followStartPending = (scene, flag);
        TryFollowStart();
    }

    /// <summary>
    /// (coop) The start went through in the game of a player who does not run the boss (they used the First Weaver's
    /// shrine): their copy went on alone and the boss slept here. This game's own start goes first when it has one coming
    /// (a talk it follows, a range that sees the friend's hero too); after 2 s without it, the start is made here.
    /// </summary>
    public void Asked(string scene, string flag) {
        if (_client.IsSceneHost && _entry is { } entry && entry.Scene == scene && entry.Flag == flag) _askedAt ??= Time.unscaledTime;
    }

    private void StartAsked() {
        if (_askedAt is not { } at || Time.unscaledTime - at < 2f) return;
        _askedAt = null;
        if (_pendingEvent != null || _pendingBattle) return;
        FindAgain();
        if (_battle != null) _pendingBattle = true;
        else if (_fsm != null && _states.Contains(_fsm.ActiveStateName)) _pendingEvent = StartEvent();
        // the friend's bench broke in their game only (the Trapper): this room is a step behind theirs
        else if (_fsm != null && _entry!.Follow is { } follow && follow.From.Split('|').Contains(_fsm.ActiveStateName)) _pendingState = follow.State;
        Debug.Log($"[BossRule] A friend started {_entry!.Boss}: " +
                  (_pendingBattle || _pendingEvent != null || _pendingState != null ? "started here too" : $"nothing to start here ({_fsm?.ActiveStateName})"));
    }

    /// <summary>The entry's start event the FSM takes where it stands (a refight's differs from the first fight's).</summary>
    private string StartEvent() {
        var events = (_entry!.Start.Event ?? "").Split('|');
        return events.FirstOrDefault(e => Takes(_fsm!.Fsm, e)) ?? events[0];
    }

    private static bool Takes(Fsm fsm, string name) =>
        (fsm.ActiveState?.Transitions ?? []).Concat(fsm.GlobalTransitions).Any(t => t.EventName == name);

    private static bool _waited;
    private static float? _heldSince;

    /// <summary>
    /// (coop) No player lies frozen while a start waits: many starts are the end of a scene that took the hero's control
    /// and leave giving it back to the fight (the First Weaver's shrine, a boss's talk). A hero held from the wait's
    /// first moment on is given back after 1.5 s without a talk open. One that had control since is left alone: they
    /// sat down on a bench or opened the inventory.
    /// </summary>
    public static void FreeHeldHero() {
        var waits = Armed is { } gate && (gate._pendingEvent != null || gate._pendingBattle) || ArenaHold.Holding;
        if (waits != _waited) {
            _waited = waits;
            _heldSince = waits ? Time.unscaledTime : null;
        }

        if (_heldSince == null || HeroController.SilentInstance is not { } hero) return;
        if (hero.acceptingInput) _heldSince = null;
        else if (DialogueHooks.Talking) _heldSince = Time.unscaledTime;
        if (_heldSince == null || Time.unscaledTime - _heldSince < 1.5f) return;
        _heldSince = null;
        Release("still held while the start waits");
    }

    public void CancelFollowStart(string scene) {
        if (_followStartPending is { } pending && pending.Scene == scene) _followStartPending = null;
        if (_entry?.Scene == scene) _fightOn = false;
    }

    /// <summary>
    /// (Silkbound) The side a hero leaves by to come in at this gate, as a door's transition gives it (TransitionPoint's
    /// gate position): its walk-in comes from it. Without one the hero kept the walk of its last room change, and one that
    /// last went the other way walked straight back out through the gate it came in at (seen in the test harness's warps:
    /// Bone_East_25 left1 to Bone_East_27 and back, the submersible's top1 to the last dock).
    /// </summary>
    internal static GlobalEnums.GatePosition LeaveFor(string entryGate) =>
        entryGate.StartsWith("left") ? GlobalEnums.GatePosition.right
        : entryGate.StartsWith("right") ? GlobalEnums.GatePosition.left
        : entryGate.StartsWith("top") ? GlobalEnums.GatePosition.bottom
        : entryGate.StartsWith("bot") ? GlobalEnums.GatePosition.top
        : GlobalEnums.GatePosition.door;

    /// <summary>
    /// (coop) The fight in this room was won (the server's outcome): nothing is left to hold. A game whose own start never
    /// went through stayed armed through the whole fight (its copy of the start FSM took the scene host's state, past the
    /// start), so the win's flag after it reloaded the room as won in another game (Tick): the friend's Grey Warrior
    /// corpse vanished 74 ms after the death.
    /// </summary>
    public void Won(string scene) {
        if (_entry?.Scene == scene) Disarm();
    }

    /// <summary>
    /// (0.3.54) Whether this game's hero has been able to move since the room came up. Before it a room still brings them
    /// in (the fall into Lost Lace's arena takes 5 s): a fight that started then left them in its intro, held, or in
    /// both at once.
    /// </summary>
    public static bool Arrived { get; private set; }

    public static void LookArrived() =>
        Arrived |= HeroController.SilentInstance is { acceptingInput: true, cState.transitioning: false };

    public static void NewRoom() => Arrived = false;

    private float _nextFind;

    /// <summary>
    /// A start on a part of the boss (the kelp crew's Inspect Region) is there twice, on the original and on SSMP's copy
    /// of it, both off as the room loads: the gate armed on whichever came first, and the real start went past it (nobody
    /// waited for, the friend's arena never told). The one that is on is the start: looked for again while the held one
    /// is off.
    /// </summary>
    private void FindAgain() {
        if (_fsm != null && !_fsm.gameObject.activeInHierarchy && FindFsm(_entry!.Start) is { } found) _fsm = found;
    }

    // The start packet can arrive before this player crosses the arena trigger or its FSM reaches a start state.
    // Keep the notification until we can apply it, so the local gate stays open and the fight can still start here.
    private void TryFollowStart() {
        if (LocalOutside() || !Arrived) return;

        // every frame until the start goes through: the room is searched four times a second
        if (Time.unscaledTime >= _nextFind) {
            _nextFind = Time.unscaledTime + 0.25f;
            FindAgain();
        }

        if (_battle != null) {
            _followedBattle = _battle;
            _followedScene = _scene;
            _battle.StartBattle();
        } else if (_fsm != null && _states.Contains(_fsm.ActiveStateName) &&
                   (_pendingEvent ?? StartEvent()) is { Length: > 0 } start) {
            _fsm.SendEvent(start);
        }
    }

    /// <summary>
    /// (coop) This game's hero takes input again while this game holds the start of a boss whose start leaves the hero
    /// held (bosses.json's release) for the players not in yet: the Widow's talk ends without giving the hero back and only
    /// her roar does, which waits with her start, so the talker stood held until the last player came in. (A game that
    /// does not run her gives its hero back at her talk's end: CutsceneFollower.Release.) Not while the hero changes room,
    /// respawns or is dead.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Release(string why) {
        if (HeroController.SilentInstance is not { acceptingInput: false } hero ||
            hero.cState.transitioning || hero.cState.hazardRespawning || hero.cState.dead) return;
        hero.StartAnimationControl();   // a scene that posed the hero (the Weaver's shrine) left the pose
        hero.RegainControl();
        Debug.Log($"[BossRule] The hero takes input again: {why}");
    }

    /// <summary>
    /// This game's player is outside the arena (the wait rule off lets a fight start without it): its arena stays
    /// open, so its gates do not shut it out.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public bool LocalOutside() =>
        _entry != null && !Presence.Collect(_entry, _client, _area).Any(p => p.Id == Presence.LocalId && p.InArea);

    /// <summary>
    /// The fight was won: a wave arena this game started only because the scene host's had (FollowStart) ends here too,
    /// and so does any other wave arena of the room still fighting here (Bone_East_25's starts from its boss's own FSM).
    /// Their waves count SSMP's hidden originals of the enemies, which never leave, so they never ended by themselves
    /// and kept the friend shut in after the fight.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public void EndFollowed(string scene) {
        var followed = _followedScene == scene ? _followedBattle : null;
        _followedBattle = null;
        if (_client.IsSceneHost) {
            // Its arenas end by their own count (a sweep could cut a later wave short), except one whose boss another
            // player's game ran to its death (a grab enemy handed on: the Swamp Shaman): the end its FSM sends went to
            // that game's arena, and this one stayed shut. Nothing of its last wave is awake here then.
            foreach (var battle in RoomObjects.Of<BattleScene>()
                         .Where(b => InRoom(b, scene) && ArenaWins.IsBossArena(scene, b) && LeftToAnother(b))) {
                battle.DoEndBattle();
                Debug.Log($"[BossRule] The fight in {scene} was won in another player's game: {battle.name} ends here");
            }

            return;
        }

        var battles = RoomObjects.Of<BattleScene>()
            .Where(b => b == followed || InRoom(b, scene)).ToList();
        var ended = battles.Where(b => (b == followed || BattleStarted(b)) && !BattleCompleted(b)).ToList();
        foreach (var battle in ended) battle.DoEndBattle();
        foreach (var battle in battles.Except(ended).Where(b => b.isActiveAndEnabled && b.openGatesOnEnd)) {
            battle.StartCoroutine(OpenWhenCompleted(battle));
        }

        Debug.Log($"[BossRule] The fight in {scene} was won: {ended.Count} wave arenas here end with the scene host's");
    }

    /// <summary>Running its last wave, with no enemy of it awake (each is another game's to run, or gone).</summary>
    private static bool LeftToAnother(BattleScene battle) =>
        battle.isActiveAndEnabled && BattleStarted(battle) && !BattleCompleted(battle) &&
        battle.currentWave >= battle.waves.Count - 1 &&
        !battle.waves.Where(wave => wave != null).SelectMany(wave => wave.transform.Cast<Transform>())
            .Any(enemy => enemy.gameObject.activeInHierarchy && enemy.GetComponent<HealthManager>() != null);

    /// <summary>
    /// A wave arena the shared save completes here (the scene host's end, synced) sends only the BG QUICK OPEN of a room
    /// loaded after its battle, which some gates do not take (Bone_East_25's ant gate waits for BG OPEN): once it is
    /// completed (the save can come after the win), its gates get the BG OPEN the scene host's had. Open gates ignore it.
    /// </summary>
    private static IEnumerator OpenWhenCompleted(BattleScene battle) {
        for (var waited = 0f; waited < 15f && !BattleCompleted(battle); waited += Time.deltaTime) yield return null;
        if (BattleCompleted(battle)) battle.SendEventToChildren("BG OPEN");
    }

    internal static readonly AccessTools.FieldRef<BattleScene, bool> BattleStarted =
        AccessTools.FieldRefAccess<BattleScene, bool>("started");

    internal static readonly AccessTools.FieldRef<BattleScene, bool> BattleCompleted =
        AccessTools.FieldRefAccess<BattleScene, bool>("completed");

    /// <summary>The room's own scene or one of its additive scenes (its boss scene: Bone_East_08_boss_golem).</summary>
    private static bool InRoom(Component c, string scene) =>
        c.gameObject.scene.name == scene || c.gameObject.scene.name.StartsWith(scene + "_");

    /// <summary>
    /// (coop) A held start shuts the catalog's onward objects named for the door this game's hero came in by (Onward):
    /// a battle gate by BG CLOSE, anything else switched on (the Last Judge's Gate L, Ant_19's Top Blocker), as the
    /// fight's own start would. The hold stops that start, so a way onward stayed open while the fight waited and a
    /// player could walk past the waiting boss (round three's walk-past sweep). Only what the start itself shuts is
    /// named, so the win opens it again as usual; the way in is never named, in the second player's game either. Not
    /// inlined: walk_past's twin switches it off with a patch.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void ShutsOnward() {
        if (_shutOnward || _entry?.Onward is not { Count: > 0 } onward) return;
        _shutOnward = true;
        var entryGate = GameManager.SilentInstance is { } gm ? gm.entryGateName : null;
        var shut = Onward.Shut(onward, entryGate);
        var found = shut.SelectMany(SceneObjects.Named)
            .Where(go => InRoom(go.transform, _scene) && (go.transform.parent == null || go.transform.parent.gameObject.activeInHierarchy))
            .ToList();
        foreach (var go in found) {
            var gate = go.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "BG Control");
            if (gate != null) gate.SendEvent("BG CLOSE");
            else go.SetActive(true);
        }

        Debug.Log($"[BossRule] Holding {_entry.Boss}: shut onward from {entryGate ?? "an unknown door"}: " +
                  $"{string.Join(", ", found.Select(go => go.name))}");
    }

    public void Disarm() {
        if (_message != "") _sendStatus(_scene, "");
        _message = "";
        _entry = null;
        _fsm = null;
        _battle = null;
        _pendingEvent = null;
        _pendingBattle = false;
        _askedAt = null;
        _pendingState = null;
        _followStartPending = null;
        _loadHeld = _loadTold = _fightOn = false;
        Loaded.Restart();
        if (Armed == this) Armed = null;
    }

    /// <summary>
    /// Once per frame: tell the room who is missing when that changes, and let a held start go once nobody is.
    /// </summary>
    public void Tick() {
        if (_entry == null) return;

        // (coop) the fight was won in another game after this room loaded (its flag arrived late: the Bell Beast's comes
        // after its silk heart memory), so the room still had the boss and its start: a friend back from a bench fought
        // it again. No start here: the room loads again, as won, by the door the hero came in by. Only once the room is
        // played: a transition begun while a load runs is dropped by the game, which would leave the room unarmed. Not
        // while the server says the fight is on here: the flag is that fight's own end, its won outcome on the way (Won).
        if (!HasFollowStart && !_entry.Flag.Contains(":") && PlayerData.instance is { } pd && pd.GetBool(_entry.Flag) &&
            GameManager.SilentInstance is { } gm && gm.GameState == GlobalEnums.GameState.PLAYING &&
            gm.sceneName == _scene && !string.IsNullOrEmpty(gm.entryGateName)) {
            Debug.Log($"[BossRule] {_entry.Boss} ({_entry.Flag}) was won in another game: {_scene} loads again, as won");
            Disarm();
            gm.BeginSceneTransition(new GameManager.SceneLoadInfo {
                SceneName = gm.sceneName, EntryGateName = gm.entryGateName, HeroLeaveDirection = LeaveFor(gm.entryGateName)
            });
            return;
        }

        if (HasFollowStart) {
            if (!_client.IsSceneHost) {
                TryFollowStart();
                return;
            }

            // If authority moved here while we were waiting, use the normal scene-host start rules.
            _followStartPending = null;
        }

        var result = Evaluate();
        // One line per held start, from the game that runs the boss (the other games hold their own arenas quietly), and
        // while a friend stands in the arena alone: their game asks for no start, and Lace only stood there
        var holding = _pendingEvent != null || _pendingBattle;
        var message = (holding || !_fightOn && _entry.Area.Kind != "room" && result.Present > 0) && WaitRuleOn && !result.Allowed && _client.IsSceneHost ? WaitRule.Message(result) : "";
        if (message != _due.Message) _due = (message, Time.unscaledTime);
        // (a newcomer's game does not know for a moment where its friend stands: "Waiting for" the one already in)
        if (message != _message && (message == "" || Time.unscaledTime - _due.At > 1f)) {
            _message = message;
            _sendStatus(_scene, message);
        }

        if (!_opened && result.Present > 0 && _entry.Opens is { } opens) {
            _opened = true;
            foreach (var over in SceneObjects.Named(opens)) over.SetActive(false);
            Debug.Log($"[BossRule] The way in to {_entry.Boss} opens: {opens}");
        }

        if (result.Allowed) StartAsked();
        if (!MayStart(result)) return;

        if (_pendingEvent != null) {
            var held = _pendingEvent;
            _pendingEvent = null;
            Debug.Log($"[BossRule] Letting {held} go to {_fsm!.FsmName} in {_fsm.ActiveStateName}");
            _fsm.SendEvent(held);
        } else if (_pendingBattle) {
            _pendingBattle = false;
            _battle!.StartBattle();
        } else if (_pendingState is { } state) {
            var room = _fsm!;
            Started();
            room.SetStateAsUpdate(state);
        }
    }

    private bool WaitRuleOn => _client.ServerSettings.BossWaitRule;

    private bool MayStart() => MayStart(Evaluate());

    private bool MayStart(WaitResult result) {
        // The scene host already authorized this start. The local hero still needs to be inside.
        if (HasFollowStart && !_client.IsSceneHost) return !LocalOutside();

        if (!(WaitRuleOn ? result.Allowed : !KeepsOutsideOpen())) {
            Loaded.Restart();
            return false;
        }

        return !_client.IsSceneHost || !WaitsRegistered() || EveryoneHasBoss();
    }

    /// <summary>
    /// (coop) In the game that runs the boss: whether every other player in the arena has said their game has the boss,
    /// or <see cref="ReadyWait.TimeoutS"/> s passed since all were in. A slow PC loads the boss scene after its hero takes
    /// control (NOTES 302): a start then left that game without her first throws, then spawned them at once.
    /// </summary>
    private bool EveryoneHasBoss() {
        var inArea = Presence.Collect(_entry!, _client, _area)
            .Where(p => p.Connected && p.InArea && p.Id != Presence.LocalId).Select(p => p.Id).ToList();
        var missing = Loaded.Missing(_scene, inArea);
        var go = Loaded.MayGo(_scene, inArea, Time.unscaledTime);
        if (missing.Count > 0 && !_loadHeld) {
            _loadHeld = true;
            Debug.Log($"[BossRule] Holding the start of {_entry!.Boss} until the games of players " +
                      $"{string.Join(", ", missing)} have it");
        }

        if (go && missing.Count > 0 && !_loadTold) {
            _loadTold = true; // asked every frame until the boss starts
            Debug.Log($"[BossRule] Starting {_entry!.Boss} without players {string.Join(", ", missing)}'s boss " +
                      $"after {ReadyWait.TimeoutS} s");
        }

        return go;
    }

    /// <summary>
    /// The fight's start waits for every game in the arena to have the boss. Not inlined: boss_ready's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsRegistered() => true;

    /// <summary>
    /// With the wait rule off, a game that does not run the boss keeps its arena open while its player is outside it,
    /// and lets the held start go once the player walks in: an arena's own start-range check also went off in the
    /// friend's game when the scene host's player walked in (the Savage Beastfly's), so its gates shut the friend out.
    /// The scene host's game starts as before, since the boss fights from there.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public bool KeepsOutsideOpen() => !_client.IsSceneHost && LocalOutside();

    private WaitResult Evaluate() {
        if (_area.Any(c => c == null)) _area = Presence.AreaColliders(_entry!);
        return WaitRule.Evaluate(Presence.Collect(_entry!, _client, _area));
    }

    /// <summary>
    /// (0.3.54) A friend's cutscene moves this game's start on by itself (Lost Lace's intro is her start): that is the
    /// start, not only a scene, or the game that runs her never gave her the health of two.
    /// </summary>
    public static void Followed(PlayMakerFSM fsm) {
        if (Armed is { _entry: not null } gate && gate._fsm == fsm && gate._states.Contains(fsm.ActiveStateName)) gate.Started(byFriend: true);
    }

    /// <summary>
    /// The fight is on; nothing more to hold.
    /// </summary>
    /// <param name="byFriend">(0.3.54) A friend's game made the start, once everyone was in: whoever is in the room counts,
    /// also one whose hero this game still shows as hidden (the friend who just landed, whose health she then lacked).</param>
    private void Started(bool byFriend = false) {
        var entry = _entry!;
        var presence = Presence.Collect(entry, _client, _area);
        if (byFriend) {
            var here = new HashSet<ushort>(_client.Players.Where(p => p.IsInLocalScene).Select(p => p.Id)) { Presence.LocalId };
            presence = presence.Select(p => p with { InArea = p.InArea || here.Contains(p.Id) }).ToList();
        }

        Debug.Log($"[BossRule] The fight with {entry.Boss} ({entry.Flag}) starts");
        Disarm();
        // The other games only let their own arena go; the boss and the server follow the scene host's game
        if (!_client.IsSceneHost) {
            _ask(entry);
            return;
        }

        ScaleBoss(entry, presence.Count(p => p.InArea));
        _fightStarted(entry, presence.Where(p => p.InArea && p.Id != Presence.LocalId).Select(p => p.Id).ToArray(),
            presence.Any(p => p.InArea && p.Id == Presence.LocalId));
    }

    /// <summary>
    /// The boss's health and phase switch points for this fight, by the host's settings and the players in the arena.
    /// Each body gets its base health from the catalog (what its room gives it at load; the game's own starting value,
    /// <c>initHp</c>, can be lower, as the Clover Dancers' 300 under their room's 580) times the multiplier, never the
    /// current health: SSMP gives a re-entered room its last stored enemy health, so scaling that would compound with
    /// every retry. SSMP's health sync gives the other games the new health.
    /// </summary>
    private void ScaleBoss(BossEntry entry, int players) {
        var settings = _client.ServerSettings;
        var multiplier = BossScaling.Multiplier(players, settings.BossHealthPerPlayer, settings.BossHealthFixed);
        if (Math.Abs(multiplier - 1f) < 0.001f) return;

        foreach (var body in entry.Boss.Split('|').SelectMany(SceneObjects.Named)
                     .Where(go => !go.name.EndsWith("(Clone)")).Select(go => go.GetComponent<HealthManager>()).Where(h => h != null)) {
            body.hp = BossScaling.ScaleHp(entry.BaseHp(body.gameObject.name), multiplier * VoidHealth(body));
        }

        ScalePhases(entry, multiplier);
        Debug.Log($"[BossRule] {entry.Boss}: health x{multiplier} for {players} players");
    }

    private static readonly AccessTools.FieldRef<BlackThreadState, bool> HasCustomHealth =
        AccessTools.FieldRefAccess<BlackThreadState, bool>("useCustomHPMultiplier");
    private static readonly AccessTools.FieldRef<BlackThreadState, float> CustomHealth =
        AccessTools.FieldRefAccess<BlackThreadState, float>("customHPMultiplier");

    /// <summary>
    /// (0.3.46) What the game multiplies a body's health by when the void has it (Act 3; BlackThreadState's setup), else
    /// 1: the catalog's is without, so Act 3's Roachkeeper Chef fell from 1200 to 900 as two players started him.
    /// </summary>
    internal static float VoidHealth(HealthManager body) =>
        !body.TryGetComponent<BlackThreadState>(out var state) || !state.IsBlackThreaded ? 1f
        : HasCustomHealth(state) ? CustomHealth(state) : 2f;

    /// <summary>
    /// The boss's phase switch points for this fight's health: each catalog phase's FSM variable, or the fixed number
    /// in its action (Fourth Chorus's), set to its base value times the multiplier.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static void ScalePhases(BossEntry entry, float multiplier) {
        foreach (var phase in entry.Phases) {
            var fsm = SceneObjects.Named(phase.Object).Where(go => !go.name.EndsWith("(Clone)"))
                .SelectMany(go => go.GetComponents<PlayMakerFSM>()).FirstOrDefault(f => f.FsmName == phase.Fsm);
            if (fsm == null) { // a game update renamed it (the Conductor's Custom Stun Control, 1.1.33404)
                Debug.LogWarning($"[BossRule] {entry.Boss}: phase {phase.Object}/{phase.Fsm} not found, not scaled");
                continue;
            }

            var value = BossScaling.ScaleThreshold(phase.Value, multiplier);
            var number = phase.Var != null
                ? fsm.FsmVariables.GetVariable(phase.Var)
                : fsm.FsmStates.FirstOrDefault(state => state.Name == phase.State)?.Actions
                    .FirstOrDefault(action => action.GetType().Name == phase.Action) is { } found
                    ? found.GetType().GetField(phase.Field ?? "")?.GetValue(found)
                    : null;
            switch (number) {
                case FsmInt whole:
                    whole.Value = (int) Math.Round(value, MidpointRounding.AwayFromZero);
                    break;
                case FsmFloat real:
                    real.Value = value;
                    break;
            }
        }
    }

    /// <summary>
    /// The start FSM an entry names: on an object the catalog names, with that FSM name and one of its start states;
    /// an active original before an inactive one or a pool copy.
    /// </summary>
    public static PlayMakerFSM? FindFsm(BossStart start) {
        var states = (start.State ?? "").Split('|');
        return SceneObjects.Named(start.Object!).SelectMany(go => go.GetComponents<PlayMakerFSM>())
            .Where(f => f.FsmName == start.Fsm && f.FsmStates.Any(s => states.Contains(s.Name)))
            .OrderByDescending(f => f.gameObject.activeInHierarchy)
            .ThenBy(f => f.gameObject.name.EndsWith("(Clone)"))
            .FirstOrDefault();
    }

    public static BattleScene? FindBattle(BossStart start) =>
        SceneObjects.Named(start.Object!).Select(go => go.GetComponent<BattleScene>()).Where(b => b != null)
            .OrderByDescending(b => b.gameObject.activeInHierarchy).FirstOrDefault();

    /// <summary>
    /// (coop) A fight's start (its FSM's start event in a start state, or its BattleScene's start) that comes before the
    /// 0.5 s look found it arms the gate on it, so it is held as any start: with a player in the start range as the
    /// boss scene came in, the Vampire Gnat's fight began before the look, unheld (nobody waited for the friend) and at
    /// its base health and switch points. The FSM's name is compared first: this runs for every FSM event until a gate
    /// is armed in a boss room.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static StartGate? ArmOnStart(Fsm? fsm, FsmEvent? fsmEvent, BattleScene? battle) {
        if (Unarmed is not { } unarmed) return null;
        var entries = unarmed.Entries;
        for (var i = 0; i < entries.Count; i++) {
            var entry = entries[i];
            var start = entry.Start;
            if (battle != null) {
                if (start.Kind != "battleScene" || !SceneObjects.Is(battle.gameObject, start.Object!)) continue;
                unarmed.Gate.Arm(entry, null, battle);
                return Armed;
            }

            if (start.Kind == "battleScene" || fsm == null || fsmEvent == null || start.Fsm != fsm.Name ||
                fsm.Owner is not PlayMakerFSM owner || !start.StartsOn(fsm.ActiveStateName, fsmEvent.Name) ||
                !SceneObjects.Is(owner.gameObject, start.Object!)) {
                continue;
            }

            unarmed.Gate.Arm(entry, owner, null);
            return Armed;
        }

        return null;
    }

    private static float _exitToldAt = -10f;

    /// <summary>
    /// (coop) Prefix on <c>TransitionPoint.TryDoTransition</c> (every walk-through exit): while this room's fight start is
    /// held, a hero inside leaves only by the door it came in by, as the fight's own start would shut it in. The hold
    /// keeps the arena's gates open for the players still coming, so the first one in could walk out the far side and
    /// skip the boss (a friend past the Moss Mother, 2026-12-10); the catalog's onward gates (Onward) named only six
    /// rooms' ways out. A hero whose way in is not one of the room's exits (a bench, a respawn) is not held back.
    /// A shut exit turns the hero back as the game's own turn-back does (a hero facing away): out of its trigger, stopped,
    /// so nobody walks on past the room's edge, off screen, or down a pit with no floor.
    /// </summary>
    public static bool TryDoTransitionPrefix(TransitionPoint __instance, Collider2D heroCollider) {
        if (!StaysShut(__instance)) return true;
        var exit = __instance.GetComponent<Collider2D>().bounds;
        var hero = heroCollider.bounds;
        var back = __instance.GetGatePosition() switch {
            GlobalEnums.GatePosition.right => new Vector2(exit.min.x - hero.max.x, 0f),
            GlobalEnums.GatePosition.left => new Vector2(exit.max.x - hero.min.x, 0f),
            GlobalEnums.GatePosition.top => new Vector2(0f, exit.min.y - hero.max.y),
            GlobalEnums.GatePosition.bottom => new Vector2(0f, exit.max.y - hero.min.y),
            _ => Vector2.zero
        };
        if (heroCollider.GetComponent<Rigidbody2D>() is { } body) {
            var v = body.linearVelocity;
            body.linearVelocity = back.x != 0f ? new Vector2(0f, v.y) : back.y != 0f ? new Vector2(v.x, 0f) : v;
        }

        heroCollider.transform.Translate(back, Space.World);
        return false;
    }

    /// <summary>
    /// (0.3.47) Prefix on <c>TransitionPoint.Interact</c> (Up at a door): the same for a door, which was left open (Seth's room
    /// and Bone_East_25 have one behind the boss). Nothing has been taken from the hero yet, so the press just does nothing.
    /// </summary>
    public static bool InteractPrefix(TransitionPoint __instance) => !StaysShut(__instance);

    /// <summary>Whether an exit is held: a start waits in its room, and it is not the way this game's hero came in.</summary>
    private static bool StaysShut(TransitionPoint exit) {
        var gate = Armed;
        var boss = gate != null && (gate._pendingEvent != null || gate._pendingBattle) && gate.WaitRuleOn;
        var scene = boss ? gate!._scene : ArenaHold.Holding ? GameManager.SilentInstance?.sceneName : null;
        if (scene == null || !InRoom(exit, scene)) return false;
        var entry = GameManager.SilentInstance is { } gm ? gm.entryGateName : null;
        if (string.IsNullOrEmpty(entry) || exit.gameObject.name == entry ||
            !TransitionPoint.TransitionPoints.Exists(t => t && t.gameObject.name == entry && InRoom(t, scene))) {
            return false;
        }

        if (Time.unscaledTime - _exitToldAt > 5f) {
            _exitToldAt = Time.unscaledTime;
            Debug.Log($"[BossRule] Holding {(boss ? gate!._entry?.Boss : "the arena")}: {exit.gameObject.name} stays shut until the fight starts");
        }

        return true;
    }

    /// <summary>
    /// Prefix on <c>Fsm.ProcessEvent(FsmEvent, FsmEventData)</c>: swallow a start event while players are missing.
    /// </summary>
    public static bool ProcessEventPrefix(Fsm __instance, FsmEvent fsmEvent) {
        var gate = Armed ?? (Unarmed == null ? null : ArmOnStart(__instance, fsmEvent, null));
        if (gate?._fsm == null || fsmEvent == null || __instance.Name != gate._entry!.Start.Fsm) return true;
        if (!gate._events.Contains(fsmEvent.Name) || !gate._states.Contains(__instance.ActiveStateName)) return true;
        gate.FindAgain();
        if (__instance != gate._fsm.Fsm) return true;
        // an event this state does not take is no start (kept as the held one, it would be let go into nothing)
        if (gate._events.Count > 1 && !Takes(__instance, fsmEvent.Name)) return true;

        if (gate.MayStart()) {
            gate.Started();
            return true;
        }

        if (gate._pendingEvent != fsmEvent.Name) {   // (a range asks again every frame a hero stands in it)
            Debug.Log($"[BossRule] Holding {fsmEvent.Name} in {__instance.ActiveStateName} of {__instance.Name}");
        }

        gate._pendingEvent = fsmEvent.Name;
        gate.ShutsOnward();
        if (gate._entry!.Release) Release("the fight's start waits for the players not in yet");
        return false;
    }

    /// <summary>
    /// Prefix on <c>BattleScene.StartBattle</c>: hold a wave arena's start while players are missing.
    /// </summary>
    public static bool StartBattlePrefix(BattleScene __instance) {
        var gate = Armed ?? (Unarmed == null ? null : ArmOnStart(null, null, __instance));
        if (gate?._battle == null || __instance != gate._battle) return true;

        if (gate.MayStart()) {
            gate.Started();
            return true;
        }

        gate._pendingBattle = true;
        gate.ShutsOnward();
        return false;
    }
}
