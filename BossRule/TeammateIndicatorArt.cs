using System;
using System.IO;
using TMProOld;
using UnityEngine;
using UnityEngine.UI;

namespace BossRule;

/// <summary>
/// (Silkbound) A teammate marker's art: the horned mask and pleated cloak derived from the MIT launcher's
/// <c>hornetSvg</c> (Launcher/wwwroot/app.js:18-39, viewBox 84x96), read from the embedded PNGs; the small filled
/// arrow drawn in code; a player's dress colour from their skin id; and the name font and style SSMP's own player
/// names use (TrajanPro-Bold SDF, kept in the player's exact case).
/// </summary>
internal static class TeammateIndicatorArt {
    /// <summary>The name's muted off-white, with a dark outline, as SSMP's name tags have.</summary>
    public static readonly Color NameColor = Hex(0xE4DFDA);

    /// <summary>
    /// The 8 dress colours as the Launcher shows them (Launcher/Core/ProfileSettingsService.cs:13-23), by
    /// <see cref="DressColors"/> index. SSMP sends only the skin id; this is the launcher's swatch for it.
    /// </summary>
    private static readonly Color[] DressPresets = {
        Hex(0xc93b44), Hex(0xdf6e30), Hex(0xd9aa3c), Hex(0x4ca35d),
        Hex(0x38a49c), Hex(0x487fd2), Hex(0x8d58c8), Hex(0xcc5d99)
    };

    private static Sprite? _mask;
    private static Sprite? _dress;
    private static Sprite? _mapMask;
    private static Sprite? _mapDress;
    private static Sprite? _arrow;

    /// <summary>The ivory horned mask (never tinted), or null if the embedded art is missing.</summary>
    public static Sprite? Mask => _mask ??= Load("mask.png");

    /// <summary>The white-to-grey pleated cloak, made to be multiplied by a tint, or null if the art is missing.</summary>
    public static Sprite? Dress => _dress ??= Load("dress.png");

    /// <summary>The map pin's chunkier, brighter mask, or the in-game one when that art is missing.</summary>
    public static Sprite? MapMask => _mapMask ??= Load("map_mask.png") ?? Mask;

    /// <summary>The map pin's brighter pleated cloak (still made to be tinted), or the in-game one when it is missing.</summary>
    public static Sprite? MapDress => _mapDress ??= Load("map_dress.png") ?? Dress;

    /// <summary>The small warm-ivory arrow, pointing right at angle 0.</summary>
    public static Sprite Arrow => _arrow ??= MakeArrow();

    /// <summary>The game's name font (TrajanPro-Bold SDF), or null before SSMP has loaded it.</summary>
    public static TMP_FontAsset? NameFont => SSMP.Ui.Resources.FontManager.InGameNameFont;

    /// <summary>
    /// A player's dress colour: the launcher's swatch of their dress index (from the skin id SSMP sends), red for
    /// the game's own skin or a folder skin, and an HSV fallback for a hue that is not one of the 8 presets.
    /// </summary>
    public static Color DressTint(byte skinId) {
        if (SSMP.Game.Client.Skin.DressColors.Hue(skinId) is not { } hue) return DressPresets[0];
        for (var i = 0; i < SSMP.Game.Client.Skin.DressColors.All.Length && i < DressPresets.Length; i++) {
            if (Mathf.Approximately(SSMP.Game.Client.Skin.DressColors.All[i].Hue, hue)) return DressPresets[i];
        }

        return Color.HSVToRGB(hue, 0.62f, 0.85f);
    }

    /// <summary>A stretched, never-clickable image under <paramref name="parent"/>.</summary>
    public static Image AddImage(Transform parent, string name, Sprite? sprite) {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.enabled = sprite != null;   // a missing sprite would draw a white box
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    /// <summary>The name text as SSMP's name tags style it: the game's name font, muted off-white, dark outline, one line with an ellipsis past its width.</summary>
    public static void StyleName(TextMeshProUGUI text) {
        text.font = NameFont;
        text.fontSize = 18f;
        text.color = NameColor;
        text.outlineWidth = 0.2f;
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.OverflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
    }

    private static Color Hex(uint rgb) =>
        new(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);

    /// <summary>An embedded PNG as a sprite, found by its file name whatever the project's root namespace is.</summary>
    private static Sprite? Load(string file) {
        var assembly = typeof(TeammateIndicatorArt).Assembly;
        var name = Array.Find(assembly.GetManifestResourceNames(),
            n => n.EndsWith(file, StringComparison.OrdinalIgnoreCase));
        if (name == null || assembly.GetManifestResourceStream(name) is not { } stream) return null;
        using (stream)
        using (var memory = new MemoryStream()) {
            stream.CopyTo(memory);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            if (!texture.LoadImage(memory.ToArray())) {
                UnityEngine.Object.Destroy(texture);
                return null;
            }

            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>
    /// The arrow: a small solid triangle pointing right, muted warm ivory with a soft dark outline, drawn by
    /// supersampled coverage (no glow, no neon, no third asset).
    /// </summary>
    private static Sprite MakeArrow() {
        const int size = 24;
        const int samples = 4;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        var outer = (A: new Vector2(22f, 12f), B: new Vector2(4.5f, 2.5f), C: new Vector2(4.5f, 21.5f));
        var inner = (A: new Vector2(20.5f, 12f), B: new Vector2(6.5f, 4.5f), C: new Vector2(6.5f, 19.5f));
        var ink = new Color(0.16f, 0.13f, 0.12f, 0.85f);
        var fill = Hex(0xDDD6D0);
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++) {
            for (var x = 0; x < size; x++) {
                var (r, g, b, a) = (0f, 0f, 0f, 0f);
                for (var sy = 0; sy < samples; sy++) {
                    for (var sx = 0; sx < samples; sx++) {
                        var p = new Vector2(x + (sx + 0.5f) / samples, y + (sy + 0.5f) / samples);
                        var c = Inside(p, inner) ? fill : Inside(p, outer) ? ink : Color.clear;
                        r += c.r * c.a;
                        g += c.g * c.a;
                        b += c.b * c.a;
                        a += c.a;
                    }
                }

                var count = samples * samples;
                pixels[y * size + x] = a <= 0f
                    ? new Color32(0, 0, 0, 0)
                    : new Color32((byte) (r / a * 255f), (byte) (g / a * 255f), (byte) (b / a * 255f), (byte) (a / count * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Whether a point lies inside a triangle (its barycentric half-planes agree).</summary>
    private static bool Inside(Vector2 p, (Vector2 A, Vector2 B, Vector2 C) t) {
        var d1 = (p.x - t.B.x) * (t.A.y - t.B.y) - (t.A.x - t.B.x) * (p.y - t.B.y);
        var d2 = (p.x - t.C.x) * (t.B.y - t.C.y) - (t.B.x - t.C.x) * (p.y - t.C.y);
        var d3 = (p.x - t.A.x) * (t.C.y - t.A.y) - (t.C.x - t.A.x) * (p.y - t.A.y);
        var hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
        var hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(hasNegative && hasPositive);
    }
}
