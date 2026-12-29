using System.Collections.Generic;
using System.Linq;
using TMProOld;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) Players' name tags stacked where they would overlap. SSMP puts each tag (Username) 1.5 above its Hornet,
/// so two players standing close had both names drawn on one line, one through the other ("XBOXGUESTEAMHOST", side by
/// side on the fishing boat, 2026-12-17). Each frame every shown tag goes back to its own height; then, in name order (the
/// same in every game), one that overlaps a tag placed before it goes up just above that one.
/// </summary>
internal static class NameTags {
    private const float Above = 1.5f;
    private const float Gap = 0.15f;

    private static readonly List<TextMeshPro> Tags = new(), Shown = new();
    private static readonly List<Bounds> Placed = new();   // the lowest first
    private static float _nextFind;

    /// <summary>Once per frame while connected.</summary>
    public static void Tick() {
        if (Time.unscaledTime >= _nextFind) {
            _nextFind = Time.unscaledTime + 1f;
            Tags.Clear();
            // SSMP's tag hangs on this game's hero and on each other player's container
            var holders = (ArenaHold.Client?.Players ?? []).Select(p => p.PlayerObject != null ? p.PlayerObject.transform.parent : null)
                .Append(HeroController.SilentInstance?.transform);
            Tags.AddRange(holders.Select(h => h != null ? h.Find("Username")?.GetComponent<TextMeshPro>() : null).Where(t => t != null)!);
        }

        Shown.Clear();
        foreach (var tag in Tags) if (tag && tag.gameObject.activeInHierarchy && tag.transform.parent) Shown.Add(tag);
        if (Shown.Count > 1) Shown.Sort(static (a, b) => string.CompareOrdinal(a.text, b.text));
        Placed.Clear();
        foreach (var tag in Shown) {
            var tf = tag.transform;
            var parent = tf.parent.position;
            tf.position = new Vector3(parent.x, parent.y + Above, tf.position.z);
            if (tag.GetComponent<Renderer>() is not { } drawn) continue;
            var bounds = drawn.bounds;
            // lifted past every placed tag it meets, the lowest first; once clear, it stays
            foreach (var other in Placed) {
                if (bounds.max.x <= other.min.x || bounds.min.x >= other.max.x) continue;
                if (bounds.max.y <= other.min.y || bounds.min.y >= other.max.y) continue;
                var lift = other.max.y + Gap - bounds.min.y;
                tf.position += Vector3.up * lift;
                bounds.center += Vector3.up * lift;
            }

            var at = Placed.FindIndex(p => p.min.y > bounds.min.y);
            Placed.Insert(at < 0 ? Placed.Count : at, bounds);
        }
    }
}
