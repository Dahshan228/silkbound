using SSMP.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// The catalog's cutscenes (cutscenes.json) played together by the players in a room. Each game runs its own cutscene
/// FSM on its own hero; each state one game's FSM enters on its own, from the cutscene's start on, goes to the other games
/// in the room (a numbered <see cref="CutsceneState"/>), and moves their FSM there when its <see cref="CutsceneRun"/> says
/// so. Without it a cutscene played only in the game whose player set it off: a trigger
/// its hero touched, a talk, a bind or a Needolin only that game heard.
/// </summary>
internal sealed class CutsceneFollower {
    private readonly IReadOnlyList<CutsceneEntry> _catalog;
    private readonly Action<string, string, string, ushort> _send;
    private readonly Func<bool> _runsBoss;
    private readonly List<Watched> _watched = new();
    private string? _scene;
    private float _nextFind;

    // Set while this game's FSM goes to a state another game's entered, so that state is not sent back
    private static bool _following;

    private sealed class Watched {
        public CutsceneEntry Entry = null!;
        public PlayMakerFSM? Fsm;
        // (Silkbound) the same FSM on its enemy's copy, when it is an enemy's part (the Town Assault captain under the
        // Pirate Boss): where SSMP shows that enemy by its copy, the copy's part is the one its player talks to
        public PlayMakerFSM? Part;
        public CutsceneRun Run = null!;
        public readonly List<(PlayMakerFSM Fsm, Action<FsmState> Handler)> Hooks = new();

        /// <summary>The one of the two that runs in this game: the copy's part while it is on, else the room's own.</summary>
        public PlayMakerFSM Live => Part != null && Part.isActiveAndEnabled ? Part : Fsm!;
    }

    /// <param name="send">Sends that this room's cutscene (scene, name) entered a state, the run's how-manyth told.</param>
    /// <param name="runsBoss">Whether this game runs the room's enemies and boss (SSMP's scene host).</param>
    public CutsceneFollower(IReadOnlyList<CutsceneEntry> catalog, Action<string, string, string, ushort> send,
        Func<bool> runsBoss) {
        _catalog = catalog;
        _send = send;
        _runsBoss = runsBoss;
    }

    /// <summary>
    /// Once per frame: a new room's cutscenes are watched, each once its object has loaded (a room's parts can load a
    /// moment after it).
    /// </summary>
    public void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            Stop();
            _scene = scene;
            if (scene == null) return;
            foreach (var entry in CutsceneCatalog.InRoom(_catalog, scene).Where(e => e.Follow && (!e.KeepsHero || FollowsRides()))) {
                _watched.Add(new Watched { Entry = entry, Run = new CutsceneRun(entry.Start, entry.Skip) });
            }
        }

        foreach (var w in _watched) {
            if (w.Fsm != null && w.Run is { Started: true, Leads: true } && Late(w)) Hurry(w.Fsm, w.Entry);
        }

        // a room's look for its cutscene FSMs reads every FSM loaded: at most twice a second until all are found; an
        // enemy's copy (made after the room loads, again after a takeover) is looked for on after that
        if (Time.unscaledTime < _nextFind || _watched.Count == 0) return;
        _nextFind = Time.unscaledTime + 0.5f;
        foreach (var w in _watched) {
            if (w.Fsm == null) {
                if (Find(w.Entry) is not { } fsm) continue;
                w.Fsm = fsm;
                Debug.Log($"[BossRule] The cutscene {w.Entry.Name} is watched ({fsm.ActiveStateName}, its run " +
                          $"{(w.Run.Started ? w.Run.Leads ? "leading" : "following" : "not started")})");
                Hook(w, fsm);
            }

            if (w.Part == null && CopyPart(w.Fsm) is { } part) {
                w.Part = part;
                CopyParts.Add(part.Fsm);
                Debug.Log($"[BossRule] The cutscene {w.Entry.Name} is watched on its enemy's copy too ({part.ActiveStateName})");
                Hook(w, part);
            }
        }
    }

    /// <summary>
    /// (0.3.54) A boss's intro in the game of a player who came into her running fight: it is over for the others, and
    /// she fights. It held this player for a quarter of a minute while she hit them, and told the others to start it over.
    /// </summary>
    private static bool Late(Watched w) => w.Entry.Intro && Spectate.CameLate;

    /// <summary>One step of such an intro each frame: every state still does what it does as it is entered (the lights, the
    /// camera, the hero given back at its end), and waits for nothing.</summary>
    private static void Hurry(PlayMakerFSM fsm, CutsceneEntry entry) {
        if (fsm.Fsm.ActiveState?.Transitions.FirstOrDefault() is not { } next) return;
        fsm.SendEvent(next.EventName);
        if (fsm.ActiveStateName == entry.Release) Debug.Log($"[BossRule] The intro {entry.Name} rushed past: its fight was on before");
    }

    private void Hook(Watched w, PlayMakerFSM fsm) {
        Action<FsmState> handler = state => {
            // (0.3.27) a bind, parry or Needolin this game's player pressed: the others take the same step
            if (!_following && w.Run.Started && PressLeft(fsm) is { } from) {
                _send(_scene!, w.Entry.Name, CutscenePress.Encode(from, state.Name), 0);
            }
            if (w.Run.Entered(state.Name, _following) && !Late(w)) _send(_scene!, w.Entry.Name, state.Name, w.Run.Sent);
            // a following game, or one that does not run the room's boss (whose own start would give it back)
            // (a crest cancelled by a hit on its setter at the stab ends at Cancel, giving only the setter back)
            var ends = state.Name == w.Entry.Release || state.Name == w.Entry.Cancel;
            if (w.Run.Started && (!w.Run.Leads || !_runsBoss()) && ends) Release(w.Entry, state.Name);
            // the cutscene is over: what its FSM does next (the Seamstress's next talk) is each game's own
            if (w.Run.Started && ends && EndsAtRelease()) {
                w.Run = new CutsceneRun(w.Entry.Start, w.Entry.Skip);
            }
        };
        fsm.Fsm.StateChanged += handler;
        w.Hooks.Add((fsm, handler));
    }

    /// <summary>The watched cutscene FSMs on an enemy's copy (<see cref="Watched.Part"/>).</summary>
    private static readonly HashSet<Fsm> CopyParts = new();

    /// <summary>
    /// (Silkbound) Postfix on <c>GetIsCrestUnlocked.IsTrue</c>: a crest shrine puts itself away once its crest is had, but
    /// it is also what wakes the hero who comes back to it from the crest's scene. A friend back first has the crest, which
    /// is everyone's: the shrine of the one after them was gone, and their hero lay there held for good (the Pirate
    /// Captain's, 2026-12-23: the friend closed the crest's message ten seconds after the host).
    /// </summary>
    public static void CrestUnlockedPostfix(HutongGames.PlayMaker.Actions.GetIsCrestUnlocked __instance, ref bool __result) {
        if (__result && CutsceneRun.WakesHero(GameManager.SilentInstance?.GetEntryGateName(), __instance.Fsm?.GameObjectName, __instance.State?.Name)) {
            __result = false;
        }
    }

    /// <summary>
    /// (Silkbound) Postfix on <c>Tk2dPlayAnimationWait.OnEnter</c>: a watched cutscene on an enemy's copy waits its clip's
    /// own length. The copy's animator plays the scene host's clips, so a clip the copy's cutscene played itself never
    /// completed there: the Town Assault captain's Jump Away stopped at the Pirate Boss's Antic Q in the friend's game, and
    /// its SUBS DEPART (the subs leaving, the after-battle light) never came.
    /// </summary>
    public static void CopyClipWaitPostfix(Tk2dPlayAnimationWait __instance) {
        if (!CopyParts.Contains(__instance.Fsm) || __instance.Finished) return;
        var animator = __instance.Fsm.GetOwnerDefaultTarget(__instance.Target)?.GetComponent<tk2dSpriteAnimator>();
        var clip = animator != null ? animator.GetClipByName(__instance.ClipName.Value) : null;
        if (clip == null) return;
        var seconds = clip.frames.Length / Mathf.Max(clip.fps, 1f);
        var state = __instance.State;
        var entered = state.RealStartTime;
        MonoBehaviourUtil.Instance.StartCoroutine(End());

        System.Collections.IEnumerator End() {
            yield return new WaitForSeconds(seconds);
            if (__instance.Finished || __instance.Fsm?.ActiveState != state || state.RealStartTime != entered) yield break;
            __instance.Fsm.Event(__instance.AnimationCompleteEvent);
            __instance.Finish();
        }
    }

    /// <summary>The same FSM on the part of its enemy's copy (SSMP's), when the FSM's object is an enemy's part.</summary>
    private static PlayMakerFSM? CopyPart(PlayMakerFSM fsm) =>
        SSMP.Game.Client.Entity.Entity.CopyPartOf(fsm.transform, out _) is { } part
            ? part.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == fsm.FsmName)
            : null;

    /// <summary>(Rebind) Whether one of this room's followed cutscenes is playing.</summary>
    public bool Playing => _watched.Any(w => w.Run.Started);

    /// <summary>The room changed or the connection ended: nothing is watched.</summary>
    public void Stop() {
        foreach (var (fsm, handler) in _watched.SelectMany(w => w.Hooks).Where(h => h.Fsm != null)) {
            fsm.Fsm.StateChanged -= handler;
        }
        _watched.Clear();
        CopyParts.Clear();
        _scene = null;
    }

    /// <summary>Another game in this room sent that its cutscene (by name) entered a state, its run's seq-th told.</summary>
    public void Received(string scene, string name, string state, ushort seq) {
        if (scene != _scene) return;
        if (_watched.FirstOrDefault(w => w.Entry.Name == name && w.Fsm != null) is not { } watched) return;
        // sequence 0: another player's press (CutscenePress), not a state its run told
        if (seq == 0) {
            if (CutscenePress.Decode(state) is { } step) Press(watched.Live, step, watched.Entry);
            return;
        }

        Follow(watched.Live, watched.Run, seq, state, watched.Entry);
    }

    /// <summary>
    /// The state this game's FSM just left on its player's press (a bind, a parry, the Needolin: a press event of one of
    /// its listeners took the transition), or null.
    /// </summary>
    private static string? PressLeft(PlayMakerFSM fsm) {
        var left = fsm.Fsm.PreviousActiveState;
        if (left == null) return null;
        var presses = left.Actions
            .Where(a => a.Enabled && CutscenePress.ListenerTypes.Contains(a.GetType().Name))
            .SelectMany(a => CutscenePress.PressFields.Select(f => a.GetType().GetField(f)?.GetValue(a) as FsmEvent))
            .Where(e => e != null)
            .Select(e => e!.Name);
        return CutscenePress.IsPress(fsm.Fsm.LastTransition?.EventName, presses) ? left.Name : null;
    }

    /// <summary>Another game's player pressed on from a state this game's FSM is in: it takes the same step.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Press(PlayMakerFSM fsm, (string From, string To) step, CutsceneEntry entry) {
        if (!fsm.isActiveAndEnabled || MidRoomChange() || !CutscenePress.Moves(step, fsm.ActiveStateName)) return;
        _following = true;
        try {
            fsm.SetStateAsUpdate(step.To);
        } finally {
            _following = false;
        }

        Debug.Log($"[BossRule] The cutscene {entry.Name} takes another player's press: {step.From} -> {step.To}");
    }

    /// <summary>
    /// This game's cutscene FSM goes to the state another game's entered, when its run says so (a start it has not made, or
    /// a later state it has not entered).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Follow(PlayMakerFSM fsm, CutsceneRun run, ushort seq, string state, CutsceneEntry? entry = null) {
        // an FSM off in this game (the opening's, once this game's values say it played) never runs on to its end, so its
        // follow would hold this game's hero for good
        if (!fsm.isActiveAndEnabled) {
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) is off: {state} not followed");
            return;
        }

        // a crest reloads its room in each game, and the leader's can end its reload and tell Set Return while this
        // one's is under way (seen under lag): an FSM is not set in the middle of its room change, and this game's
        // own entry plays the rest
        if (MidRoomChange()) {
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) between rooms: " +
                      $"{state} not followed");
            return;
        }

        if (!run.Follows(seq, state, fsm.ActiveStateName)) return;

        // a ride whose states would take this game's hero along (the caravan's fade and room change): what the room shows
        if (entry?.LeaveAt is { Count: > 0 } leaveAt) {
            RideLeave.Told(fsm, state, leaveAt.Contains(state));
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) plays another game's {state} here");
            return;
        }

        var starting = !run.Started;
        var keepsHero = entry?.KeepsHero == true;  // a ride is its rider's: this game's hero stays its player's
        _following = true;
        try {
            StartGate.Followed(fsm);
            // the setter's own walk up to it (a shrine's interaction) took that hero's control before the start: this
            // game's hero stops with it; the cutscene's end gives both back (the shrine's Set Finished)
            if (starting && !keepsHero && HeroController.SilentInstance is { } hero) hero.RelinquishControl();
            if (!keepsHero) CloseMessages();
            fsm.SetStateAsUpdate(state);
        } finally {
            _following = false;
        }

        Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) follows another game's to {state}");
    }

    /// <summary>
    /// The messages up in this game (a crest's, an item's, a skill's) closed as their end closes them: the setter's
    /// game closed its own and went on. Left up, a crest's message was torn down by its room's reload before it ended,
    /// and its pause of pickups, the inventory and the pause menu stayed (UIMsgProxy.SetIsInMsg(false) never ran).
    /// (Silkbound) A skill's, an Ancestral Art's or a tool's message blocks the hero's input (SkillGetMsg.Spawn's
    /// AddInputBlocker) until its own end: stopped here, that end never came, and the follower's hero stood still for good
    /// after the leader's shrine (Silk Spear, 2026-11-24), taking input but blocked.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void CloseMessages() {
        // a message's object is active only while it shows (UIMsgBase.DoMsg turns it off at its end)
        foreach (var msg in UnityEngine.Object.FindObjectsByType<UIMsgProxy>(FindObjectsSortMode.None)) {
            msg.StopAllCoroutines();
            msg.SetIsInMsg(false);
            HeroController.SilentInstance?.RemoveInputBlocker(msg);
            msg.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Whether a run ends at its release state. An NPC's cutscene FSM is the NPC's whole life (the Seamstress's
    /// Dialogue): a run that went on told her next talk to the other games, which followed it, its lines on their
    /// screens and their heroes held.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool EndsAtRelease() => true;

    /// <summary>Whether the rides (keeps_hero: the Bellway's beast, the caravan) are followed (0.3.21).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // ride_follow's twin switches it off with a patch (it then reads false)
    public static bool FollowsRides() => true;

    /// <summary>Whether this game's hero is between rooms: its room change has not ended.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool MidRoomChange() => HeroController.SilentInstance is { cState.transitioning: true };

    /// <summary>
    /// This game's cutscene reached the entry's release state with its hero still held, where nothing in this game gives
    /// it back: the Widow's talk (End) leaves the hero to her roar, which runs only in the game that runs her; a shrine
    /// followed past its End (a late or lost state) reaches Set Finished held. The hero takes input again here, unless
    /// it is changing room, respawning or dead.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Release(CutsceneEntry entry, string at) {
        if (HeroController.SilentInstance is not { acceptingInput: false } hero ||
            hero.cState.transitioning || hero.cState.hazardRespawning || hero.cState.dead) {
            var h = HeroController.SilentInstance;
            Debug.Log($"[BossRule] The cutscene {entry.Name} gives nothing back at {at}: " + (h == null
                ? "no hero"
                : $"accepting input {h.acceptingInput}, transitioning {h.cState.transitioning}, " +
                  $"respawning {h.cState.hazardRespawning}, dead {h.cState.dead}, locks {h.HeroLockState}"));
            return;
        }
        hero.StartAnimationControl();
        hero.RegainControl();
        Debug.Log($"[BossRule] The cutscene {entry.Name} gives the hero back at {at}");
    }

    /// <summary>
    /// The entry's FSM on the object at its path in this room, an active one first. (Silkbound) The path may be the
    /// object's last part only (<see cref="CutsceneCatalog.PathMatches"/>): Bay_02's trap shrine sits under Chapel States, its
    /// entry said Present/Crest Get Shrine, and no game ever followed the DLC's opening. An enemy copy's part is never
    /// the room's own (<see cref="Watched.Part"/> finds that one).
    /// </summary>
    private static PlayMakerFSM? Find(CutsceneEntry entry) {
        var name = entry.Object.Substring(entry.Object.LastIndexOf('/') + 1);
        return RoomObjects.AllFsms()
            .Where(f => f.FsmName == entry.Fsm && f.gameObject.name == name && !InCopy(f.transform) &&
                        CutsceneCatalog.PathMatches(PathOf(f.transform), entry.Object))
            .OrderByDescending(f => PathOf(f.transform) == entry.Object)
            .ThenByDescending(f => f.gameObject.activeInHierarchy)
            .FirstOrDefault();
    }

    /// <summary>Whether the object is (in) an enemy's copy SSMP made.</summary>
    private static bool InCopy(Transform t) {
        for (; t != null; t = t.parent) {
            if (SSMP.Game.Client.Entity.Entity.OriginalOf(t.gameObject) != null) return true;
        }
        return false;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
