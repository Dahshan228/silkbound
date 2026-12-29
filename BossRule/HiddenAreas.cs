using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.21) The room's hidden areas, each uncovered here while another player's body is inside it
/// (<see cref="HiddenArea"/>): a Remasker through the game's own ForceUncovered, which nothing else in the game sets (its
/// own fade runs, and it saves the area as found, as the doer's game does); an Unmasker, which uncovers for good, through
/// its own Uncover (Bone_01's Secret Mask opened on the walker's screen only). A blackout mask's cover sprites are hidden
/// here while it is open for another player and this game's own hero is outside it (<see cref="HiddenArea.HidesCover"/>).
/// </summary>
internal static class HiddenAreas {
    private const float LookEvery = 0.25f;

    /// <summary>The bodies of the other players in this room; set by the client add-on.</summary>
    public static Func<IEnumerable<GameObject>>? Friends;

    private static readonly AccessTools.FieldRef<Remasker, bool> BlackoutRef =
        AccessTools.FieldRefAccess<Remasker, bool>("blackoutMask");

    private static readonly AccessTools.FieldRef<Remasker, bool> InsideRef =
        AccessTools.FieldRefAccess<Remasker, bool>("isInside");

    private static readonly AccessTools.FieldRef<Remasker, SpriteRenderer[]> SpritesRef =
        AccessTools.FieldRefAccess<Remasker, SpriteRenderer[]>("childSprites");

    private static readonly AccessTools.FieldRef<Remasker, bool> InverseRef =
        AccessTools.FieldRefAccess<Remasker, bool>("inverse");

    private static readonly AccessTools.FieldRef<Remasker, TeamCherry.NestedFadeGroup.NestedFadeGroupBase> LinkedRef =
        AccessTools.FieldRefAccess<Remasker, TeamCherry.NestedFadeGroup.NestedFadeGroupBase>("linkedInverseGroup");

    private static bool _connected;

    // the blackout covers this hid: only these are shown again (a cover the game itself turned off stays off)
    private static readonly HashSet<SpriteRenderer> Hidden = [];

    private static string? _scene;
    private static float _nextLook;
    private static (Remasker Mask, Collider2D[] Areas)[] _masks = [];
    private static (Unmasker Mask, Collider2D[] Areas)[] _unmaskers = [];
    private static readonly List<BoxCollider2D> Bodies = [];

    /// <summary>Every frame: each mask uncovered for whoever else is inside it; none while not connected.</summary>
    public static void Tick(bool connected) {
        _connected = connected;
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene || Time.unscaledTime >= _nextLook) {
            if (scene != _scene) Hidden.RemoveWhere(sprite => !sprite);
            _scene = scene;
            _nextLook = Time.unscaledTime + LookEvery;
            _masks = RoomObjects.Of<Remasker>().Select(m => (m, m.GetComponents<Collider2D>())).ToArray();
            _unmaskers = RoomObjects.Of<Unmasker>().Select(m => (m, m.GetComponents<Collider2D>())).ToArray();
        }

        if (_masks.Length + _unmaskers.Length == 0) return;
        Bodies.Clear();
        if (connected && Friends != null) {
            foreach (var friend in Friends()) {
                if (friend && friend.GetComponent<BoxCollider2D>() is { enabled: true } body) Bodies.Add(body);
            }
        }

        foreach (var (unmasker, areas) in _unmaskers) {
            if (unmasker && unmasker.isActiveAndEnabled && HiddenArea.OpenFor(false, Inside(areas))) {
                unmasker.Uncover();  // once: it does nothing when already uncovered
            }
        }

        foreach (var (mask, areas) in _masks) {
            if (!mask) continue;
            var blackout = BlackoutRef(mask);
            var open = HiddenArea.OpenFor(blackout, Inside(areas), InverseRef(mask));
            if (mask.ForceUncovered != open) {
                Debug.Log($"[BossRule] Hidden area {(open ? "opened" : "left")} for another player: {mask.name} ({scene})");
                mask.ForceUncovered = open;
            }
            if (blackout) Show(mask, !HiddenArea.HidesCover(true, open, InsideRef(mask)), scene);
        }
    }

    /// <summary>
    /// (Silkbound) After a mask's alpha changed (Remasker.OnAlphaChanged sets its linked inverse group to 1 - alpha): the
    /// group stays hidden while this game's hero is outside, so an area opened for a friend dims nothing here.
    /// </summary>
    public static void AlphaChangedPostfix(Remasker __instance) {
        if (HiddenArea.HidesOutsideCover(_connected, InsideRef(__instance)) && LinkedRef(__instance) is { } group && group) {
            group.AlphaSelf = 0f;
        }
    }

    // a blackout mask's cover sprites drawn or hidden; shown again only those this hid
    private static void Show(Remasker mask, bool shown, string? scene) {
        var changed = false;
        foreach (var sprite in SpritesRef(mask) ?? []) {
            if (!sprite) continue;
            if (!shown && sprite.enabled) {
                sprite.enabled = false;
                changed = Hidden.Add(sprite) | changed;
            } else if (shown && Hidden.Remove(sprite)) {
                sprite.enabled = true;
                changed = true;
            }
        }
        if (changed) Debug.Log($"[BossRule] Blackout cover {(shown ? "shown" : "hidden")} for another player: {mask.name} ({scene})");
    }

    private static bool Inside(Collider2D[] areas) {
        foreach (var body in Bodies) {
            foreach (var area in areas) {
                if (area && area.enabled && Physics2D.Distance(area, body).isOverlapped) return true;
            }
        }

        return false;
    }
}
