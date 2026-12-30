using System;
using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Util;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.54) Lost Lace's cross slash (Abyss_Cocoon): what she throws out catches a hero, who is hidden and held until her
/// own script slashes and lets them go (Do CrossSlash, CS Slam). Her catchers fly in every game, but she runs in the
/// scene host's only: a friend who was caught stayed gone for good (Nexus, 2026-12-30: "non-host can vanish"), and she
/// went on as if she had missed. Now the caught player's game plays the slash and its end on its own hero, and tells the
/// scene host's, where she vanishes and comes out over the one she caught.
/// </summary>
internal static class CrossSlash {
    /// <summary>What an ArenaFollow's state starts with when it names the player she caught.</summary>
    public const string Prefix = "Caught: ";

    private const string Room = "Abyss_Cocoon", Boss = "Lost Lace Boss", Slash = "Do CrossSlash", Slam = "CS Slam";
    private static readonly string[] Going = ["CS Tele", "CS Ready", Slash, Slam];

    /// <summary>Tells the room's other games (set by the client add-on).</summary>
    public static Action<string>? Send;

    private static PlayMakerFSM? _lace;
    private static EventRegister? _caught;
    private static FsmGameObject? _victim;   // whom her slash is on: this game's hero, or a friend's
    private static float _nextLook, _until;

    /// <summary>Once per frame, while connected.</summary>
    public static void Tick() {
        if (GameManager.SilentInstance?.sceneName != Room) return;
        if (_lace == null || _caught == null) {
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + 0.5f;
            _victim = null;
            _lace = RoomObjects.AllFsms().FirstOrDefault(f => f != null && f.FsmName == "Control" && f.gameObject.name == Boss);
            if (_lace == null) return;
            _caught = new GameObject("Silkbound Cross Slash").AddComponent<EventRegister>();
            _caught.SubscribedEvent = "CAUGHT HORNET";
            _caught.ReceivedEvent += Caught;
        }

        // her slash on a friend is over (or never came): the next one is this game's hero's again
        if (_victim is { } victim && victim.Value != Hero && !Going.Contains(_lace.ActiveStateName) &&
            (Time.time > _until || _lace.ActiveStateName == "CS Flip Back")) {
            Turn(Hero, own: true);
        }
    }

    private static GameObject? Hero => HeroController.SilentInstance is { } hero ? hero.gameObject : null;

    /// <summary>Her catcher has this game's hero.</summary>
    private static void Caught() {
        if (MultiHits.NotSceneHost?.Invoke() != true || HeroController.SilentInstance is not { } hero || _lace == null) return;
        Debug.Log("[BossRule] Lost Lace's cross slash caught this game's hero: it ends here");
        Send?.Invoke(MultiHits.Username?.Invoke() ?? "");
        MonoBehaviourUtil.Instance.StartCoroutine(End(hero, _lace));
    }

    /// <summary>Her two states as they go on the hero they hold, without her: she is a copy here.</summary>
    private static IEnumerator End(HeroController hero, PlayMakerFSM lace) {
        var slash = lace.FsmStates.First(s => s.Name == Slash).Actions;
        var slam = lace.FsmStates.First(s => s.Name == Slam).Actions;
        if (lace.FsmVariables.GetFsmGameObject("Self") is { } self && self.Value == null) self.Value = lace.gameObject;

        var at = hero.transform.position;
        at = hero.transform.position = new Vector3(Mathf.Clamp(at.x, 14f, 46f), Mathf.Clamp(at.y, 11f, 14f), at.z);
        var blades = SceneObjects.Named("Lost_Lace_Cross_Slash").FirstOrDefault();
        if (blades != null) {
            var size = blades.transform.localScale;
            blades.SetActive(false);
            blades.transform.position = new Vector3(at.x, at.y, blades.transform.position.z);
            blades.transform.localScale = new Vector3(Mathf.Abs(size.x) * Mathf.Sign(hero.transform.localScale.x), size.y, size.z);
            blades.SetActive(true);
        }

        foreach (var sound in slash.OfType<AudioPlayerOneShotSingle>()) sound.OnEnter();
        var started = Time.time;
        foreach (var cut in slash.OfType<SendMessageDelay>().OrderBy(m => m.delay.Value)) {
            yield return new WaitForSeconds(Mathf.Max(0f, started + cut.delay.Value - Time.time));
            if (Lost(hero)) break;
            hero.TakeQuickDamageSimple(cut.functionCall.IntParameter.Value);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, started + 1.2f - Time.time));
        if (blades != null) blades.SetActive(false);
        if (hero == null) yield break;
        hero.GetComponent<MeshRenderer>().enabled = true;
        PlayMakerFSM.BroadcastEvent("HERO GRAB END");
        if (lace != null) lace.FsmVariables.GetFsmBool("Caught Hornet").Value = false;   // should this game run her from here on
        if (Lost(hero)) {
            // something else brought them down in it: they lie in their cocoon or watch, not in sight
            yield return null;
            if (hero != null && (Rebind.IsDown || Spectate.Watching)) hero.GetComponent<MeshRenderer>().enabled = false;
            yield break;
        }

        hero.transform.position = new Vector3(hero.transform.position.x, 6.6f, at.z);
        foreach (var action in slam.Where(a => a is AudioPlayerOneShotSingle or DamageHeroDirectly or SpawnObjectFromGlobalPool)) action.OnEnter();
        hero.ActivateVoidAcid();
        if (SceneObjects.Named("Cross Slash Splash").FirstOrDefault(g => g.transform.parent == null || g.transform.parent.gameObject.activeInHierarchy) is { } splash) {
            splash.transform.position = new Vector3(hero.transform.position.x, 5f, splash.transform.position.z);
            splash.SetActive(true);
        }
    }

    /// <summary>Gone from the room, dead or down: nothing more of the slash lands.</summary>
    private static bool Lost(HeroController hero) =>
        hero == null || hero.cState.dead || hero.cState.transitioning || Rebind.IsDown || Spectate.Watching || GameManager.SilentInstance?.sceneName != Room;

    /// <summary>A friend's game says she has their hero: here, where she runs, she goes for them.</summary>
    public static void Received(string name) {
        if (_lace == null || MultiHits.SceneHost?.Invoke() != true || MultiHits.PlayerObject?.Invoke(name) is not { } friend) return;
        var caught = _lace.FsmVariables.GetFsmBool("Caught Hornet");
        if (caught.Value || Going.Contains(_lace.ActiveStateName)) return;   // she is at it already, with this game's hero
        Debug.Log($"[BossRule] Lost Lace's cross slash caught {name}: she goes for them ({_lace.ActiveStateName})");
        Turn(friend, own: false);
        _until = Time.time + 3f;
        caught.Value = true;
    }

    /// <summary>Whom her slash is on. What it does to the hero themselves is left to the game of the one she caught.</summary>
    private static void Turn(GameObject? to, bool own) {
        var actions = _lace!.FsmStates.Where(s => s.Name is Slash or Slam).SelectMany(s => s.Actions).ToList();
        if (_victim == null) {
            _victim = new FsmGameObject("Silkbound Caught") { UseVariable = true };
            foreach (var action in actions) {
                foreach (var field in action.GetType().GetFields()) {
                    if (field.GetValue(action) is FsmGameObject { UseVariable: true, Name: "Hero" }) field.SetValue(action, _victim);
                    else if (field.GetValue(action) is FsmOwnerDefault { OwnerOption: OwnerDefaultOption.SpecifyGameObject, GameObject: { UseVariable: true, Name: "Hero" } } target) target.GameObject = _victim;
                }
            }
        }

        _victim.Value = to;
        foreach (var action in actions) {
            if (action is DamageHeroDirectly or SendMessageDelay or CallMethodProper || action is SetMeshRenderer { gameObject: { } shown } && shown.GameObject == _victim ||
                action is SetPosition2d { gameObject: { } moved } && moved.GameObject == _victim) action.Enabled = own;
        }
    }
}
