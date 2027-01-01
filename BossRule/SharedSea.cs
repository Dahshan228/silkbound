using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.47) One sea for everyone. Each game started its own as it loaded the room: the swell the boats, the submersible and
/// the islands lie on (a 12 second loop) and the crests drawn on it were as far apart as the two loads. Both now go by the
/// host's clock, asked for every second. The swell is moved over gently where it has already been seen; the
/// crests' shader runs on the room's own time, so their strips are given what sets it ahead (<see cref="SeaRule"/>). The
/// submersible sways on top of the swell, from a moment each game drew at random: that goes by the clock too.
/// </summary>
internal static class SharedSea {
    private const float AskEvery = 1f;
    private const float CatchUp = 0.5f;   // how much faster or slower than its own pace the sea may go to fall into step

    private sealed class Swell {
        public VectorCurveAnimator Animator = null!;
        public bool Started;
    }

    private sealed class Sway {
        public AmbientSway Part = null!;
        public bool Set;
        public float? Rest;   // the height one that does not sway goes back to
    }

    private sealed class Strip {
        public Renderer Renderer = null!;
        public Vector4 Texture;
        public float Speed, Depth, Frequency, WaveSpeed;
    }

    private static readonly AccessTools.FieldRef<VectorCurveAnimator, float> Elapsed = AccessTools.FieldRefAccess<VectorCurveAnimator, float>("elapsed");
    private static readonly AccessTools.FieldRef<VectorCurveAnimator, float> Duration = AccessTools.FieldRefAccess<VectorCurveAnimator, float>("duration");
    private static readonly AccessTools.FieldRef<VectorCurveAnimator, bool> Loop = AccessTools.FieldRefAccess<VectorCurveAnimator, bool>("loop");
    private static readonly AccessTools.FieldRef<AmbientSway, float> SwayTime = AccessTools.FieldRefAccess<AmbientSway, float>("time");
    private static readonly AccessTools.FieldRef<AmbientSway, float> SwayOffset = AccessTools.FieldRefAccess<AmbientSway, float>("timeOffset");
    private static readonly AccessTools.FieldRef<AmbientSway, float> SwayNext = AccessTools.FieldRefAccess<AmbientSway, float>("nextUpdateTime");
    private static readonly AccessTools.FieldRef<AmbientSway, bool> SwayOn = AccessTools.FieldRefAccess<AmbientSway, bool>("active");
    private static readonly int TextureId = Shader.PropertyToID("_MainTex_ST");
    private static readonly int DepthId = Shader.PropertyToID("_WaveOffsetZ");

    private static readonly List<Swell> Swells = new();
    private static readonly List<Strip> Strips = new();
    private static readonly List<Sway> Sways = new();
    private static readonly MaterialPropertyBlock Block = new();
    private static ClockRule _clock = new();
    private static Action<double>? _ask;
    private static float _nextAsk;
    private static double _last;
    private static int _jumps;
    private static double _ahead;
    private static float _nextSet;

    /// <summary>The host's clock right now; null alone, and until its first answer.</summary>
    public static double? Clock => _clock.Known ? _clock.At(Time.realtimeSinceStartupAsDouble) : null;

    /// <summary>A frame just stood still: what goes by the clock goes all the way to its place, not gently.</summary>
    public static bool Jumping => _jumps > 0;

    public static void Patch(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(VectorCurveAnimator), nameof(VectorCurveAnimator.StartAnimation), [typeof(bool)]),
            postfix: new HarmonyMethod(typeof(SharedSea), nameof(StartedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(AmbientSway), "Start"),
            postfix: new HarmonyMethod(typeof(SharedSea), nameof(SwayPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), "HeroFollowTransform"),
            prefix: new HarmonyMethod(typeof(SharedSea), nameof(FollowPrefix)));
    }

    /// <summary>(0.3.55) Thrown up out of the submersible, the hero goes along with its hatch: the game adds all it has moved
    /// since the start, again every physics step. Its own sea always starts rising, and throws them only higher; the
    /// shared one may be falling, and a stalled frame as the room loads moves it far at once: they were pulled back
    /// down into the hatch (the host at the Armada, 4 of 10). Connected, each move counts once.</summary>
    public static bool FollowPrefix(HeroController __instance, Transform followTransform, ref IEnumerator __result) {
        if (_ask == null) return true;
        __result = Follow(__instance.Body, followTransform);
        return false;
    }

    private static IEnumerator Follow(Rigidbody2D hero, Transform gate) {
        var wait = new WaitForFixedUpdate();
        Vector2 last = gate.position;
        while (gate != null) {
            Vector2 now = gate.position;
            hero.position += now - last;
            last = now;
            yield return wait;
        }
    }

    public static void Connect(Action<double> ask) {
        _ask = ask;
        _nextAsk = 0f;
    }

    /// <summary>Alone again: the sea goes on from where it is, by this game's own time.</summary>
    public static void Disconnect() {
        _ask = null;
        _clock = new ClockRule();
    }

    public static void Received(double asked, double host) => _clock.Answered(asked, Time.realtimeSinceStartupAsDouble, host);

    /// <summary>The submersible, in the Blue Island's basement the part it hangs from, and the Armada's far ships. The game's other swaying things
    /// (lamps, ropes) keep a moment of their own each, or they would all swing as one.</summary>
    public static void SwayPostfix(AmbientSway __instance) {
        // Treasure Island stops it on the black screen a hero arrives on (then slides it in, with them on it), and the
        // basement for as long as a hero is near: each game where its own had got to, up to a hero's height apart. Those two
        // never start to move. The island's ride in also goes level while the swell moves under it, and left it as high or low
        // as the swell had been: it settles back to its own height on the water
        var hangs = __instance.transform.Find("submersible parent/submersible_outer") != null;
        if (__instance.name != "submersible_outer" && !hangs && !__instance.name.StartsWith("airship_", StringComparison.Ordinal)) return;
        var still = _ask != null && (hangs || __instance.transform.parent?.parent?.name == "Storm");
        if (still) __instance.enabled = false;
        Sways.RemoveAll(s => s.Part == null);
        Sways.Add(new Sway { Part = __instance, Rest = still ? __instance.transform.localPosition.y : null });
    }

    /// <summary>The seas' movers are all named so ("Ocean Parent", "Ocean Set Parent", "Ocean Parent fast flow"), but for the
    /// caves seen from the submersible's window: there every loop is a sea.</summary>
    public static void StartedPostfix(VectorCurveAnimator __instance) {
        if (!Loop(__instance) || Duration(__instance) <= 0f || !__instance.name.Trim().StartsWith("Ocean", StringComparison.Ordinal) &&
            __instance.gameObject.scene.name != "Bay_Submersible") return;
        Forget();
        Swells.RemoveAll(s => s.Animator == __instance);
        Swells.Add(new Swell { Animator = __instance });
        foreach (var renderer in __instance.GetComponentsInChildren<MeshRenderer>(true)) {
            var water = renderer.sharedMaterial;
            if (water == null || water.shader.name != "Custom/OceanWater" || Strips.Any(s => s.Renderer == renderer)) continue;
            Strips.Add(new Strip {
                Renderer = renderer, Texture = water.GetVector(TextureId), Speed = water.GetFloat("_Speed"), Depth = water.GetFloat(DepthId),
                Frequency = water.GetFloat("_WaveFrequency"), WaveSpeed = water.GetFloat("_WaveSpeed")
            });
        }

        _nextSet = 0f;
    }

    public static void Tick() {
        var now = Time.realtimeSinceStartupAsDouble;
        if (_ask != null && Time.unscaledTime >= _nextAsk) {
            _nextAsk = Time.unscaledTime + AskEvery;
            _ask(now);
        }

        if (!_clock.Known) return;
        var clock = _clock.At(now);
        // a frame that stood still (a room loading) jumps anyway, and the game counts only part of it, in the frames after:
        // all the way then
        if (now - _last > 0.25) _jumps = 4;
        _last = now;
        var most = _jumps-- > 0 ? float.MaxValue : Time.deltaTime * CatchUp;
        foreach (var sway in Sways) {
            if (sway.Part == null) continue;
            if (sway.Rest is { } rest) {
                var at = sway.Part.transform.localPosition;
                if (at.y != rest) sway.Part.transform.localPosition = new Vector3(at.x, Mathf.MoveTowards(at.y, rest, Time.deltaTime * CatchUp), at.z);
                continue;
            }

            if (!sway.Part.isActiveAndEnabled || !SwayOn(sway.Part)) continue;
            ref var time = ref SwayTime(sway.Part);
            if (sway.Set) {
                time += Math.Max(-most, Math.Min(most, (float) clock - time));
                continue;
            }

            time = (float) clock;
            SwayOffset(sway.Part) = 0f;
            SwayNext(sway.Part) = 0f;
            sway.Set = true;
        }

        if (Swells.Count == 0) return;
        Forget();
        foreach (var swell in Swells) {
            ref var elapsed = ref Elapsed(swell.Animator);
            var duration = Duration(swell.Animator);
            elapsed = (float) SeaRule.Toward(elapsed, SeaRule.Wrap(clock, duration), duration,
                swell.Started && swell.Animator.ShouldUpdate ? most : duration);   // out of sight it stands still
            swell.Started = true;
        }

        // the shader's own time stands still in a hit's freeze and starts again with each room
        var ahead = clock - Time.timeSinceLevelLoadAsDouble;
        var off = ahead - _ahead;
        if (Math.Abs(off) < 0.01 && Time.unscaledTime < _nextSet) return;
        _ahead = Math.Abs(off) > 1 ? ahead : _ahead + Math.Max(-most, Math.Min(most, off));
        _nextSet = Time.unscaledTime + 1f;   // again now and then: a strip's tint may be set with a block of its own
        foreach (var strip in Strips) {
            strip.Renderer.GetPropertyBlock(Block);
            var texture = strip.Texture;
            texture.z = SeaRule.Scroll(texture.z, texture.x, strip.Speed, _ahead);
            Block.SetVector(TextureId, texture);
            Block.SetFloat(DepthId, SeaRule.Depth(strip.Depth, strip.Frequency, strip.WaveSpeed, strip.Renderer.bounds.center.z, _ahead));
            strip.Renderer.SetPropertyBlock(Block);
        }
    }

    private static void Forget() {
        Swells.RemoveAll(s => s.Animator == null || !s.Animator.isActiveAndEnabled);
        Strips.RemoveAll(s => s.Renderer == null);
    }
}
