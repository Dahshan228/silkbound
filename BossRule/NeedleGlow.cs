using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TeamCherry.NestedFadeGroup;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (Silkbound) A hero whose needle burns, is poisoned or salted glows for as long as it lasts: the game's repeating flash
/// on her, a light around her and embers (HeroNailImbuement.SetElement). The others saw her element on each slash only, and a
/// plain hero in between. Her game says the element with her look (<see cref="HeroShown.Element"/>); each other game
/// shows it on its copy of her as the game does, from its own configs, while it is still said.
/// </summary>
internal static class NeedleGlow {
    private sealed class Glow {
        public NailElements Element;
        public SpriteFlash? Flash;
        public SpriteFlash.FlashHandle Handle;
        public NestedFadeGroupBase? Light;
        public PlayParticleEffects? Embers;
    }

    private static readonly Dictionary<ushort, (NailElements Element, float At)> Heard = new();
    private static readonly Dictionary<ushort, Glow> Glows = new();

    /// <summary>This game's hero's element, None without a glow (Salt alone has none).</summary>
    public static NailElements Own(HeroController hero) {
        var element = hero.NailImbuement.GetCurrentElement(includeNailArt: true);
        return Shines(hero.NailImbuement.GetConfig(element)) ? element : NailElements.None;
    }

    public static void Received(ushort id, NailElements element) {
        if (element == NailElements.None || !Enum.IsDefined(typeof(NailElements), element)) Heard.Remove(id);
        else Heard[id] = (element, Time.unscaledTime);
    }

    /// <summary>Once per frame: each glow put on, kept on (a copy hidden and shown again drops its flashes) or taken off.</summary>
    public static void Tick(Func<ushort, GameObject?>? playerObject, float heardFor) {
        if (Heard.Count + Glows.Count == 0) return;
        foreach (var id in Heard.Keys.Concat(Glows.Keys).Distinct().ToList()) {
            if (Heard.TryGetValue(id, out var heard) && Time.unscaledTime - heard.At < heardFor &&
                playerObject?.Invoke(id) is { activeInHierarchy: true } player) Show(id, player, heard.Element);
            else Forget(id);
        }
    }

    public static void Forget(ushort id) {
        Heard.Remove(id);
        if (!Glows.TryGetValue(id, out var glow)) return;
        Glows.Remove(id);
        if (glow.Flash != null) glow.Flash.CancelRepeatingFlash(glow.Handle);
        if (glow.Light != null) Object.Destroy(glow.Light.gameObject);
        if (glow.Embers != null) {
            glow.Embers.StopParticleSystems();
            Object.Destroy(glow.Embers.gameObject, 3f);   // those in the air burn out
        }
    }

    public static void Reset() {
        foreach (var id in Glows.Keys.ToList()) Forget(id);
        Heard.Clear();
    }

    private static bool Shines(NailImbuementConfig? config) => config != null && config.HeroFlashing.Amount > Mathf.Epsilon;

    private static void Show(ushort id, GameObject player, NailElements element) {
        if (HeroController.SilentInstance is not { } hero || hero.NailImbuement.GetConfig(element) is not { } config ||
            !Shines(config) || player.GetComponent<SpriteFlash>() is not { } flash) return;
        if (Glows.TryGetValue(id, out var glow) && glow.Element == element && glow.Flash == flash &&
            flash.IsFlashing(true, glow.Handle)) return;
        if (glow != null) {
            var said = Heard[id];
            Forget(id);
            Heard[id] = said;
        }

        var look = config.HeroFlashing;
        glow = new Glow {
            Element = element, Flash = flash,
            Handle = flash.Flash(look.Colour, look.Amount, look.TimeUp, look.StayTime, look.TimeDown, 0f, repeating: true, 0, 1)
        };
        Glows[id] = glow;
        if (config.HeroParticles) {
            glow.Embers = Object.Instantiate(config.HeroParticles, player.transform.position, Quaternion.identity, player.transform);
            // the game's own follow this game's hero; and their crackle is for the one who burns
            foreach (var part in glow.Embers.GetComponentsInChildren<MonoBehaviour>(true)) {
                if (part.GetType().Name.Contains("Follow")) Object.DestroyImmediate(part);
            }
            foreach (var sound in glow.Embers.GetComponentsInChildren<AudioSource>(true)) sound.enabled = false;
            glow.Embers.PlayParticleSystems();
        }

        if (AccessTools.Field(typeof(HeroNailImbuement), "imbuedHeroLightGroup")?.GetValue(hero.NailImbuement) is not
            NestedFadeGroupBase light || light == null) return;
        // the hero's own light, copied where it is on her
        glow.Light = Object.Instantiate(light, player.transform);
        glow.Light.transform.localPosition = hero.transform.InverseTransformPoint(light.transform.position);
        var (size, on) = (light.transform.lossyScale, player.transform.lossyScale);
        glow.Light.transform.localScale = new Vector3(Math.Abs(size.x / on.x), Math.Abs(size.y / on.y), 1f);
        glow.Light.gameObject.SetActive(true);
        if (glow.Light.GetComponentInChildren<SpriteRenderer>(true) is { } sprite) sprite.color = config.ExtraHeroLightColor;
        glow.Light.AlphaSelf = 0f;
        glow.Light.FadeTo(config.ExtraHeroLightColor.a, 0.2f);
    }
}
