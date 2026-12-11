using System.Collections.Generic;
using System.Linq;
using TMProOld;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) How a downed player's cocoon looks in each game: a look-only copy of the game's own death cocoon where
/// they went down (following their hero, or their Hornet's copy), dimming as its window runs out and trembling in its
/// last seconds; around another player's cocoon a glow as wide as a Bind's reach, brighter when this player stands in
/// it; a small copy at the screen's edge toward another player's cocoon out of view; the first times in a session,
/// "Bind to free" over it. Keyed by player id; <see cref="Self"/> is this game's own player.
/// </summary>
internal static class RebindLook {
    /// <summary>The key of this game's own player's cocoon (SSMP's client API has no local player id).</summary>
    public const ushort Self = ushort.MaxValue;

    private const float DimTo = 0.35f;
    private const float TrembleS = 3f;
    private const float Tremble = 0.05f;
    private const float MarkerScale = 0.4f;
    private const float MarkerInset = 0.06f;
    private const int Hints = 3;

    private sealed class Look {
        public GameObject Cocoon = null!;
        public GameObject? Marker;
        public SpriteRenderer? Reach;
        public Transform Follow = null!;
        public float Start;
        public float Window;
        public float Z;
    }

    private static readonly Dictionary<ushort, Look> Looks = new();
    private static int _hintsShown;

    /// <summary>A player's cocoon at <paramref name="follow"/>; <paramref name="name"/> (another player's) for the hint.</summary>
    /// <param name="passed">Seconds of the window gone already (a player who came in after the down).</param>
    public static void Show(ushort player, Transform follow, float window, string? name = null, float passed = 0f) {
        Hide(player);
        if (Copy() is not { } cocoon) return;

        var look = new Look { Cocoon = cocoon, Follow = follow, Start = Time.unscaledTime - passed, Window = window, Z = cocoon.transform.position.z };
        if (player != Self) {
            look.Marker = Copy();
            if (look.Marker != null) {
                look.Marker.transform.localScale *= MarkerScale;
                look.Marker.SetActive(false);
            }

            if (_hintsShown < Hints) {
                _hintsShown++;
                HintFor(cocoon.transform, name);
            }

            look.Reach = ReachGlow(cocoon);
        } else if (window <= 0) {
            HintFor(cocoon.transform, null, "Hold Jump to let go");
        }

        Looks[player] = look;
        Place(look);
    }

    public static void Hide(ushort player) {
        if (!Looks.TryGetValue(player, out var look)) return;
        Looks.Remove(player);
        if (look.Cocoon) Object.Destroy(look.Cocoon);
        if (look.Marker) Object.Destroy(look.Marker);
    }

    /// <summary>Once per frame: each cocoon at its player, its window's dimming and trembling, its edge marker.</summary>
    public static void Tick() {
        foreach (var (player, look) in Looks.ToList()) {
            if (!look.Cocoon || !look.Follow) {
                Hide(player);
                continue;
            }

            Place(look);
            var left = look.Window - (Time.unscaledTime - look.Start);
            // (coop) a down with no window (0) stays lit: it ends only by a rescue or a let go
            var k = Mathf.Lerp(DimTo, 1f, look.Window > 0 ? Mathf.Clamp01(left / look.Window) : 1f);
            Tint(look.Cocoon, k);
            if (look.Window > 0 && left < TrembleS) look.Cocoon.transform.position += (Vector3) (Random.insideUnitCircle * Tremble);
            if (look.Marker) {
                Mark(look);
                Tint(look.Marker!, k);
            }

            if (look.Reach) {
                // brighter while this player stands where a Bind frees them; a slow breath otherwise
                var hero = HeroController.SilentInstance;
                var d = hero != null ? look.Follow.position - hero.transform.position : Vector3.positiveInfinity;
                var a = (RebindRule.AtCocoon(d.x, d.y) ? ReachNear : ReachFar) * k * (0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f));
                look.Reach!.color = new Color(ReachColor.r, ReachColor.g, ReachColor.b, a);
            }
        }
    }

    /// <summary>Every cocoon gone (the connection ended); the hints count again next session.</summary>
    public static void Clear() {
        foreach (var player in Looks.Keys.ToList()) Hide(player);
        _hintsShown = 0;
    }

    private static void Place(Look look) {
        var at = look.Follow.position;
        look.Cocoon.transform.position = new Vector3(at.x, at.y, look.Z);
    }

    /// <summary>The marker at the camera view's edge toward a cocoon out of view, hidden while it is in view.</summary>
    private static void Mark(Look look) {
        var camera = GameCameras.instance != null ? GameCameras.instance.mainCamera : null;
        if (camera == null) return;

        var at = look.Cocoon.transform.position;
        var view = camera.WorldToViewportPoint(at);
        var inView = view.z > 0 && view.x is >= 0 and <= 1 && view.y is >= 0 and <= 1;
        look.Marker!.SetActive(!inView);
        if (inView) return;

        var edge = new Vector3(Mathf.Clamp(view.x, MarkerInset, 1 - MarkerInset), Mathf.Clamp(view.y, MarkerInset, 1 - MarkerInset), view.z);
        var world = camera.ViewportToWorldPoint(edge);
        look.Marker.transform.position = new Vector3(world.x, world.y, at.z);
    }

    /// <summary>
    /// A look-only copy of the game's death cocoon: made under an inactive holder so none of its scripts wake, then
    /// stripped to its transforms, renderers, sprites and animators (no FSM, no hit box, no money, no sound).
    /// </summary>
    private static GameObject? Copy() {
        var prefab = GameManager.SilentInstance?.GetSceneManager()?.GetComponent<CustomSceneManager>()?.heroCorpsePrefab;
        if (prefab == null) return null;

        var holder = new GameObject("Rebind Holder");
        holder.SetActive(false);
        var cocoon = Object.Instantiate(prefab, holder.transform);
        cocoon.name = "Rebind Cocoon";
        // scripts first, a particle system's renderer before the system: Unity refuses to take a part another needs
        foreach (var c in cocoon.GetComponentsInChildren<Component>(true).Where(c => !Kept(c))
                     .OrderBy(c => c is MonoBehaviour ? 0 : c is ParticleSystemRenderer ? 1 : 2)) {
            Object.DestroyImmediate(c);
        }

        // its FSM picks the look (Normal, Rosary, Cursed) and switches it on: the plain one here
        if (cocoon.transform.Find("Appearances") is { } appearances) {
            appearances.gameObject.SetActive(true);
            foreach (Transform look in appearances) look.gameObject.SetActive(look.name == "Normal");
        }

        cocoon.transform.SetParent(null, worldPositionStays: false);
        Object.Destroy(holder);
        cocoon.SetActive(true);
        return cocoon;
    }

    /// <summary>
    /// The Bind's reach around another player's cocoon: a soft silk-white disc of <see cref="RebindRule.Reach"/> with a
    /// brighter rim at its edge, drawn just behind the cocoon.
    /// </summary>
    private static SpriteRenderer ReachGlow(GameObject cocoon) {
        var glow = new GameObject("Rebind Reach");
        glow.transform.SetParent(cocoon.transform, false);
        var s = cocoon.transform.lossyScale;
        glow.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f);
        // the cocoon's layer and order, a hair farther than it: drawn over the room behind, under the cocoon (an order
        // below it put the room's own order-0 scenery over the glow)
        glow.transform.localPosition = new Vector3(0f, 0f, 0.01f / s.z);
        var renderer = glow.AddComponent<SpriteRenderer>();
        renderer.sprite = _reachSprite ??= MakeReachSprite();
        if (cocoon.GetComponentInChildren<SpriteRenderer>() is { } front) {
            renderer.sortingLayerID = front.sortingLayerID;
            renderer.sortingOrder = front.sortingOrder;
        }

        return renderer;
    }

    private const float ReachFar = 0.35f;
    private const float ReachNear = 0.8f;
    private static readonly Color ReachColor = new(1f, 0.95f, 0.85f);
    private static Sprite? _reachSprite;

    /// <summary>A disc 2 x <see cref="RebindRule.Reach"/> units wide: faint inside, a soft rim at the reach, nothing past it.</summary>
    private static Sprite MakeReachSprite() {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++) {
            for (var x = 0; x < size; x++) {
                var r = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                var fill = 0.25f * (1f - r);
                var rim = Mathf.Exp(-Mathf.Pow((r - 0.93f) / 0.05f, 2f));
                var a = r > 1f ? 0f : Mathf.Clamp01(fill + rim);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte) (a * 255));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / (2f * RebindRule.Reach));
    }

    private static bool Kept(Component c) =>
        c is Transform or MeshFilter or tk2dBaseSprite or tk2dSpriteAnimator or Animator ||
        c is Renderer and not ParticleSystemRenderer;

    /// <summary>The cocoon's sprites at this brightness (they are white in the game's cocoon), fully opaque; not its reach glow.</summary>
    private static void Tint(GameObject cocoon, float k) {
        var c = new Color(k, k, k, 1f);
        foreach (var sprite in cocoon.GetComponentsInChildren<tk2dBaseSprite>()) sprite.color = c;
        foreach (var sprite in cocoon.GetComponentsInChildren<SpriteRenderer>()) {
            if (sprite.sprite != _reachSprite) sprite.color = c;
        }
    }

    /// <summary>"Bind to free (name)" over the cocoon, in the font and outline of SSMP's player names.</summary>
    private static void HintFor(Transform cocoon, string? name, string? say = null) {
        var hint = new GameObject("Rebind Hint");
        hint.transform.SetParent(cocoon, false);
        hint.transform.localPosition = Vector3.up * 2.6f;   // above a rescuer's own name beside it
        hint.transform.localScale = new Vector3(0.25f, 0.25f, 1f);
        var text = hint.AddComponent<TextMeshPro>();
        text.text = say ?? (string.IsNullOrEmpty(name) ? "Bind to free" : $"Bind to free {name}");
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.font = SSMP.Ui.Resources.FontManager.InGameNameFont;
        text.fontSize = 22;
        text.outlineWidth = 0.2f;
        text.outlineColor = Color.black;
    }
}
