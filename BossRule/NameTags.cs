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

    private static readonly List<TextMeshPro> Tags = new();
    private static float _nextFind;

    /// <summary>Once per frame while connected.</summary>
    public static void Tick() {
        if (Time.unscaledTime >= _nextFind) {
            _nextFind = Time.unscaledTime + 1f;
            Tags.Clear();
            Tags.AddRange(Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None).Where(t => t.gameObject.name == "Username"));
        }

        var shown = Tags.Where(t => t && t.gameObject.activeInHierarchy && t.transform.parent)
            .OrderBy(t => t.text, System.StringComparer.Ordinal).ToList();
        var placed = new List<Bounds>();
        foreach (var tag in shown) {
            var parent = tag.transform.parent.position;
            var tf = tag.transform;
            tf.position = new Vector3(parent.x, parent.y + Above, tf.position.z);
            if (tag.GetComponent<Renderer>() is not { } drawn) continue;
            var bounds = drawn.bounds;
            // lifted past every placed tag it meets, the lowest first; once clear, it stays
            foreach (var other in placed.OrderBy(b => b.min.y)) {
                if (bounds.max.x <= other.min.x || bounds.min.x >= other.max.x) continue;
                if (bounds.max.y <= other.min.y || bounds.min.y >= other.max.y) continue;
                var lift = other.max.y + Gap - bounds.min.y;
                tf.position += Vector3.up * lift;
                bounds.center += Vector3.up * lift;
            }
            placed.Add(bounds);
        }
    }
}
