using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.47) One sea for everyone. Each game started its own as it loaded the room: the swell the boats, the submersible and
/// the islands lie on (a 12 second loop) and the crests drawn on it were as far apart as the two loads. Both now go by the
/// host's clock, asked for on joining and every 10 s. The swell is moved over gently where it has already been seen; the
/// crests' shader runs on the room's own time, so their strips are given what sets it ahead (<see cref="SeaRule"/>).
/// </summary>
internal static class SharedSea {
    private const float AskEvery = 10f;
    private const float CatchUp = 0.5f;   // how much faster or slower than its own pace the sea may go to fall into step

    private sealed class Swell {
        public VectorCurveAnimator Animator = null!;
        public bool Started;
    }

    private sealed class Strip {
        public Renderer Renderer = null!;
        public Vector4 Texture;
        public float Speed, Depth, Frequency, WaveSpeed;
    }

    private static readonly AccessTools.FieldRef<VectorCurveAnimator, float> Elapsed = AccessTools.FieldRefAccess<VectorCurveAnimator, float>("elapsed");
    private static readonly AccessTools.FieldRef<VectorCurveAnimator, float> Duration = AccessTools.FieldRefAccess<VectorCurveAnimator, float>("duration");
    private static readonly AccessTools.FieldRef<VectorCurveAnimator, bool> Loop = AccessTools.FieldRefAccess<VectorCurveAnimator, bool>("loop");
    private static readonly int TextureId = Shader.PropertyToID("_MainTex_ST");
    private static readonly int DepthId = Shader.PropertyToID("_WaveOffsetZ");

    private static readonly List<Swell> Swells = new();
    private static readonly List<Strip> Strips = new();
    private static readonly MaterialPropertyBlock Block = new();
    private static ClockRule _clock = new();
    private static Action? _ask;
    private static double _asked;
    private static float _nextAsk;
    private static double _ahead;
    private static float _nextSet;

    public static void Patch(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(VectorCurveAnimator), nameof(VectorCurveAnimator.StartAnimation), [typeof(bool)]),
            postfix: new HarmonyMethod(typeof(SharedSea), nameof(StartedPostfix)));

    public static void Connect(Action ask) {
        _ask = ask;
        _nextAsk = 0f;
    }

    /// <summary>Alone again: the sea goes on from where it is, by this game's own time.</summary>
    public static void Disconnect() {
        _ask = null;
        _clock = new ClockRule();
    }

    public static void Received(double host) => _clock.Answered(_asked, Time.realtimeSinceStartupAsDouble, host);

    /// <summary>The seas' movers are all named so ("Ocean Parent", "Ocean Set Parent", "Ocean Parent fast flow").</summary>
    public static void StartedPostfix(VectorCurveAnimator __instance) {
        if (!Loop(__instance) || Duration(__instance) <= 0f || !__instance.name.Trim().StartsWith("Ocean", StringComparison.Ordinal)) return;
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
            _asked = now;
            _ask();
        }

        if (!_clock.Known || Swells.Count == 0) return;
        Forget();
        var clock = _clock.At(now);
        foreach (var swell in Swells) {
            ref var elapsed = ref Elapsed(swell.Animator);
            var duration = Duration(swell.Animator);
            elapsed = (float) SeaRule.Toward(elapsed, SeaRule.Wrap(clock, duration), duration,
                swell.Started && swell.Animator.ShouldUpdate ? Time.deltaTime * CatchUp : duration);   // out of sight it stands still
            swell.Started = true;
        }

        // the shader's own time stands still in a hit's freeze and starts again with each room
        var ahead = clock - Time.timeSinceLevelLoadAsDouble;
        var off = ahead - _ahead;
        if (Math.Abs(off) < 0.01 && Time.unscaledTime < _nextSet) return;
        _ahead = Math.Abs(off) > 1 ? ahead : _ahead + Math.Max(-Time.deltaTime * CatchUp, Math.Min(Time.deltaTime * CatchUp, off));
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
