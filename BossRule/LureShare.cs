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
/// ponytail: the lure's splashes, sounds and the taut thread's glints are not shown; the fished-up reelbugs stay the
/// fisher's.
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
    }

    private static readonly Dictionary<ushort, Remote> Remotes = new();

    private static HeroController? _hero;
    private static PlayMakerFSM? _toolFsm;
    private static FsmGameObject? _lureVar;
    private static FsmBool? _spawnedVar, _hookedVar;
    private static bool _sending;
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
        foreach (var go in new[] { remote.Lure, remote.Line, remote.Points, remote.ReelPoint }) {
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
            var t = lure.transform;
            Send(new LurePlace {
                Scene = GameManager.SilentInstance?.sceneName ?? "", X = t.position.x, Y = t.position.y,
                Angle = t.eulerAngles.z, FlipX = t.lossyScale.x < 0f, Hooked = _hookedVar?.Value ?? false, Out = true
            });
        } else if (_sending) {
            _sending = false;
            Send(new LurePlace { Scene = GameManager.SilentInstance?.sceneName ?? "", Out = false });
        }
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

        var player = PlayerObject?.Invoke(id);
        if (!player) {
            if (remote.Line) remote.Line!.SetActive(false);
            return;
        }

        if (!remote.Line && !MakeLine(remote, player!)) return;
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
    /// parent so nothing on it wakes, then stripped to its look: its sprite, its tag and its Thread Attach Point.</summary>
    private static bool MakeLure(ushort id, Remote remote) {
        if (!FindToolFsm()) return false;
        var prefab = _toolFsm!.FsmStates.FirstOrDefault(s => s.Name == "Caster Throw")?.Actions
            .OfType<SpawnObjectFromGlobalPool>().Select(a => a.gameObject.Value).FirstOrDefault(go => go);
        if (!prefab) return false;

        var hidden = new GameObject("Lure Stand-in Maker");
        hidden.SetActive(false);
        var lure = Object.Instantiate(prefab, hidden.transform);
        lure!.name = $"Linecaster Lure (remote {id})";
        foreach (Transform child in lure.transform) {
            if (child.name != "Thread Attach Point") child.gameObject.SetActive(false);
        }

        // behaviours first (some require the body or a collider), the sprite and its mesh kept
        foreach (var c in lure.GetComponents<Component>().Reverse()) {
            if (c is Transform or MeshFilter or MeshRenderer or tk2dSprite) continue;
            try { Object.DestroyImmediate(c); } catch (Exception) { if (c is Behaviour b) b.enabled = false; }
        }

        foreach (var c in lure.GetComponents<Collider2D>()) c.enabled = false;
        if (lure.GetComponent<Rigidbody2D>() is { } body) body.simulated = false;

        lure.transform.SetParent(null, false);
        Object.Destroy(hidden);
        lure.transform.position = new Vector3(remote.X, remote.Y, prefab!.transform.position.z);
        remote.Lure = lure;
        remote.Attach = lure.transform.Find("Thread Attach Point");
        return true;
    }

    /// <summary>The line: a copy of this game's hero's loose thread (a CubicBezierSpline mesh), its four points ours,
    /// from the remote Hornet's reel point (this hero's, mirrored by the remote's facing) to the stand-in.</summary>
    private static bool MakeLine(Remote remote, GameObject player) {
        var hero = HeroController.SilentInstance;
        var thread = hero ? hero!.transform.Find("Tool Effects/Linecaster Thread Loose") : null;
        var reel = hero ? hero!.transform.Find("Tool Effects/Linecaster Reel Point") : null;
        if (!thread || !reel || thread!.GetComponent<CubicBezierSpline>() == null) return false;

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
