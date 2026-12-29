using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) A hero her own game hides is hidden in the other players' games too. The game hides Hornet's own mesh
/// whenever a stand-in plays her part: a crest shrine's stab and bind (Crest Get Hornet), the pirates' tied-up Hornet
/// (Bay_Pirate_Intro), the boat's arrival, a death's shatter. SSMP sent only her place and clips, so the others saw her
/// stand on in her last clip beside it (both captured in the Sea of Sorrow's opening: one Hornet hung tied up while
/// the other stood in the air beside her). A tool's pose (the Linecaster's, on Tool Hornet) counts as shown: its clips
/// go out as hers (SSMP ToolPose).
/// The hidden game says so 4 times a second while she is hidden, once when she shows again; each other game in the
/// room hides that player's sprite until 1 s after the last word (a lost "shown" or a game gone mid-scene undoes itself).
/// Name tags go with their heroes, in every game: the hidden one's own tag too (it hung over the tied-up stand-in, across
/// the captain's dialogue frame, user 2026-12-18).
/// </summary>
internal static class HeroShows {
    /// <summary>Sends this game's hero's shown state (null while not connected).</summary>
    public static Action<HeroShown>? Send;

    /// <summary>Another player's object in this room, by id (null when not here).</summary>
    public static Func<ushort, GameObject?>? PlayerObject;

    private const float Resend = 0.25f;
    private const float HeardFor = 1f;

    private static readonly Dictionary<ushort, float> HiddenHeard = new();
    private static readonly Dictionary<ushort, (MeshRenderer Sprite, GameObject? Name)> HiddenHere = new();
    private static readonly Dictionary<ushort, float> CutsceneHeard = new();
    /// <summary>How long a hero who cannot move yet counts as arriving: the lift up to Lace takes 6.5 s without its video.</summary>
    private const float ArrivesFor = 15f;

    private static float _arrivedAt = float.NegativeInfinity;
    private static float? _controlSince;
    private static bool _moved = true;
    private static bool _sentHidden;
    private static bool _sentCutscene;
    private static byte _sentElement;
    private static GameObject? _ownNameOff;
    private static float _nextSend;

    /// <summary>A word from another player's game.</summary>
    public static void Received(HeroShown message) {
        if (message.Scene != GameManager.SilentInstance?.sceneName) return;
        if (message.Shown) HiddenHeard.Remove(message.Player);
        else HiddenHeard[message.Player] = Time.unscaledTime;
        if (message.InCutscene) CutsceneHeard[message.Player] = Time.unscaledTime;
        else CutsceneHeard.Remove(message.Player);
        NeedleGlow.Received(message.Player, (NailElements) message.Element);
    }

    /// <summary>This game loads a room: its hero arrives until she could move for half a second.</summary>
    public static void NewRoom() {
        _arrivedAt = Time.unscaledTime;
        _controlSince = null;
        _moved = false;
    }

    /// <summary>
    /// Whether a player cannot fight yet: a video on their screen, or still on their way in (this game's own:
    /// <see cref="Presence.LocalId"/>, the video only). Their hero stands in the arena, but Lace fought the friend who
    /// rode the lift first while the host still rode it. Not while this game's own hero arrives too: a room that starts
    /// its fight on heroes held still starts it for all of them.
    /// </summary>
    public static bool InCutscene(ushort id) => id == Presence.LocalId
        ? InVideo
        : !Arrives && CutsceneHeard.TryGetValue(id, out var heard) && Time.unscaledTime - heard < HeardFor;

    private static bool InVideo => GameManager.SilentInstance is { GameState: GlobalEnums.GameState.CUTSCENE };

    private static bool Arrives => !_moved && Time.unscaledTime - _arrivedAt < ArrivesFor;

    private static void LookIfMoved() {
        if (_moved) return;
        var now = Time.unscaledTime;
        if (InVideo) _arrivedAt = now;
        if (HeroController.SilentInstance is { controlReqlinquished: false } &&
            GameManager.SilentInstance is { GameState: GlobalEnums.GameState.PLAYING }) _controlSince ??= now;
        else _controlSince = null;
        _moved = now - _controlSince >= 0.5f;
    }

    /// <summary>Once per frame while connected: this game's word, and the others' sprites shown or hidden.</summary>
    public static void Tick() {
        LookIfMoved();
        if (HeroController.SilentInstance is { } hero) OwnName(hero, Shows(hero));
        SendOwn();
        var now = Time.unscaledTime;
        if (HiddenHeard.Count + HiddenHere.Count > 0) foreach (var id in HiddenHeard.Keys.Concat(HiddenHere.Keys).Distinct().ToList()) {
            var hidden = HiddenHeard.TryGetValue(id, out var heard) && now - heard < HeardFor;
            if (!hidden) HiddenHeard.Remove(id);
            if (hidden) Hide(id);
            else Show(id);
        }
        NeedleGlow.Tick(PlayerObject, HeardFor);
    }

    /// <summary>A player left the room or the session: their sprite is theirs to show again.</summary>
    public static void Forget(ushort id) {
        HiddenHeard.Remove(id);
        CutsceneHeard.Remove(id);
        NeedleGlow.Forget(id);
        Show(id);
    }

    /// <summary>The connection ended: every hidden sprite shows again.</summary>
    public static void Reset() {
        foreach (var id in HiddenHere.Keys.ToList()) Show(id);
        HiddenHeard.Clear();
        CutsceneHeard.Clear();
        NeedleGlow.Reset();
        _sentHidden = _sentCutscene = false;
        _sentElement = 0;
        _ownNameOff = null;   // SSMP takes the local tag away when the connection ends
    }

    /// <summary>Their sprite off, and their name tag (SSMP's Username, on their container) with it: two heroes hidden
    /// at one stand-in (both tied up) had both names over it, one on the other.</summary>
    private static void Hide(ushort id) {
        if (HiddenHere.ContainsKey(id)) return;
        if (PlayerObject?.Invoke(id) is not { } player || player.GetComponent<MeshRenderer>() is not { } sprite) return;
        sprite.enabled = false;
        var name = player.transform.parent?.Find("Username")?.gameObject;
        if (name != null && name.activeSelf) name.SetActive(false);
        else name = null;
        HiddenHere[id] = (sprite, name);
        Debug.Log($"[BossRule] Player {id}'s game hides their hero: hidden here too");
    }

    private static void Show(ushort id) {
        if (!HiddenHere.TryGetValue(id, out var hidden)) return;
        HiddenHere.Remove(id);
        if (hidden.Sprite != null) hidden.Sprite.enabled = true;
        if (hidden.Name != null) hidden.Name.SetActive(true);
        Debug.Log($"[BossRule] Player {id}'s hero shown again");
    }

    /// <summary>This game's own tag (SSMP's Username on the hero) off while she is hidden, back once she shows; held off
    /// each frame, since SSMP turns it on again at a scene's start.</summary>
    private static void OwnName(HeroController hero, bool shown) {
        if (!shown) {
            if (hero.transform.Find("Username")?.gameObject is { activeSelf: true } name) {
                name.SetActive(false);
                _ownNameOff = name;
            }
        } else if (_ownNameOff != null) {
            _ownNameOff.SetActive(true);
            _ownNameOff = null;
        }
    }

    private static void SendOwn() {
        if (Send == null || HeroController.SilentInstance is not { } hero ||
            GameManager.SilentInstance?.sceneName is not { } scene) return;
        var shown = Shows(hero);
        var cutscene = InVideo || Arrives;
        var element = (byte) NeedleGlow.Own(hero);
        var now = Time.unscaledTime;
        if (shown && !cutscene && element == 0 && !_sentHidden && !_sentCutscene && _sentElement == 0) return;
        if (shown == !_sentHidden && cutscene == _sentCutscene && element == _sentElement && now < _nextSend) return;
        Send(new HeroShown { Scene = scene, Shown = shown, InCutscene = cutscene, Element = element });
        _sentElement = element;
        _sentHidden = !shown;
        _sentCutscene = cutscene;
        _nextSend = now + Resend;
    }

    /// <summary>Whether this game shows its hero: her own mesh, or the tool sprite that shows her pose instead.</summary>
    private static bool Shows(HeroController hero) {
        if (hero.GetComponent<MeshRenderer>() is not { enabled: false }) return true;
        return hero.transform.Find("Tool Effects/Tool Hornet") is { } tool && tool.gameObject.activeInHierarchy &&
               tool.GetComponent<MeshRenderer>() is { enabled: true };
    }
}
