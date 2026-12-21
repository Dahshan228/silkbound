using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (Silkbound) The math of the off-screen teammate markers: whether a teammate's point is on screen (with a band of
/// hysteresis so a marker at an edge does not flicker), which edge its marker sits on, where along that edge it goes,
/// which way its arrow points, how the markers sharing one edge stack without overlapping, and how they fade.
/// Unity-free (no UnityEngine types), so BossRule.Tests compiles and checks it on its own.
/// </summary>
internal static class TeammateIndicatorLayout {
    /// <summary>The edge of the screen a marker sits on.</summary>
    public enum Edge { Left, Right, Top, Bottom }

    /// <summary>
    /// The hysteresis band, as a fraction of the viewport: a marker starts showing once its point leaves [0, 1] and
    /// stops only once it is well inside ([h, 1 - h]), so a teammate moving along an edge does not blink on and off.
    /// </summary>
    public const float Hysteresis = 0.02f;

    /// <summary>One marker's wish: the edge it is on, its ideal coordinate along that edge, whose it is, and its extent.</summary>
    public readonly struct Want {
        /// <summary>The edge it sits on.</summary>
        public readonly Edge Edge;

        /// <summary>Where it would like to be along the edge (viewport fraction: y on left/right, x on top/bottom).</summary>
        public readonly float Ideal;

        /// <summary>The player it belongs to: the tie-break that makes stacking the same in every game.</summary>
        public readonly ushort Player;

        /// <summary>How much room it needs along the edge (viewport fraction).</summary>
        public readonly float Extent;

        public Want(Edge edge, float ideal, ushort player, float extent) {
            Edge = edge;
            Ideal = ideal;
            Player = player;
            Extent = extent;
        }
    }

    /// <summary>Whether a viewport point is on screen: in front of the camera (z &gt; 0) and inside the unit square.</summary>
    public static bool InView(float x, float y, float z) => z > 0f && x >= 0f && x <= 1f && y >= 0f && y <= 1f;

    /// <summary>
    /// Whether a marker shows this frame, keeping its state inside the hysteresis band: one not showing begins once
    /// the point is off screen (or behind the camera); one showing keeps until the point is inside [h, 1 - h].
    /// </summary>
    public static bool ShouldShow(bool shown, float x, float y, float z) {
        if (z <= 0f) return true;   // behind the camera: the teammate is always off screen
        return shown
            ? x < Hysteresis || x > 1f - Hysteresis || y < Hysteresis || y > 1f - Hysteresis
            : x < 0f || x > 1f || y < 0f || y > 1f;
    }

    /// <summary>
    /// The edge a point is mostly on, from its direction out of the screen's middle: the wider of the two offsets
    /// decides (a tie goes to left/right, so a corner is stable).
    /// </summary>
    public static Edge DominantEdge(float x, float y) {
        var dx = x - 0.5f;
        var dy = y - 0.5f;
        if (Math.Abs(dx) >= Math.Abs(dy)) return dx < 0f ? Edge.Left : Edge.Right;
        return dy < 0f ? Edge.Bottom : Edge.Top;
    }

    /// <summary>
    /// The arrow's angle in radians toward a point from the marker, in screen pixels (width and height of the screen
    /// scale the viewport offsets, so a diagonal lean is true to the picture): 0 is right, pi/2 is up.
    /// </summary>
    public static float ArrowAngle(float dx, float dy, float screenWidth, float screenHeight) {
        if (dx == 0f && dy == 0f) return 0f;
        return MathF.Atan2(dy * screenHeight, dx * screenWidth);
    }

    /// <summary>The arrow's angle when it points straight out of an edge: right 0, up pi/2, left pi, down -pi/2.</summary>
    public static float OutwardAngle(Edge edge) => edge switch {
        Edge.Left => MathF.PI,
        Edge.Top => MathF.PI / 2f,
        Edge.Bottom => -MathF.PI / 2f,
        _ => 0f
    };

    /// <summary>A margin (viewport fraction) keeping half of <paramref name="extent"/> pixels inside <paramref name="size"/>.</summary>
    public static float Margin(float extent, float size) => size <= 0f ? 0f : Math.Clamp(extent / size, 0f, 0.45f);

    /// <summary>A viewport point inside the safe area (its margins kept clear on every side).</summary>
    public static (float X, float Y) Clamp(float x, float y, float marginX, float marginY) =>
        (Math.Clamp(x, marginX, 1f - marginX), Math.Clamp(y, marginY, 1f - marginY));

    /// <summary>
    /// A marker's place on its edge: the point clamped into the safe area, then split into the coordinate along the
    /// edge (y on left/right, x on top/bottom) and the one across it (the clamped edge itself).
    /// </summary>
    public static (float Along, float Across) Anchor(Edge edge, float x, float y, float marginX, float marginY) {
        var (cx, cy) = Clamp(x, y, marginX, marginY);
        return edge is Edge.Left or Edge.Right ? (cy, cx) : (cx, cy);
    }

    /// <summary>The viewport point of a marker on an edge, from its along-edge coordinate and its across one.</summary>
    public static (float X, float Y) Point(Edge edge, float along, float across) =>
        edge is Edge.Left or Edge.Right ? (across, along) : (along, across);

    /// <summary>
    /// An on-screen doorway's viewport point pinned to its gate's edge: that edge's own side, at the doorway's
    /// coordinate along it, so a corridor exit's marker stays on the side it leaves by (its arrow pointing straight
    /// out through it) instead of flipping as the hero walks up to the archway.
    /// </summary>
    public static (float X, float Y) Pinned(Edge edge, float x, float y) => edge switch {
        Edge.Left => (0f, y),
        Edge.Right => (1f, y),
        Edge.Top => (x, 1f),
        _ => (x, 0f)
    };

    /// <summary>
    /// Places the markers of each edge along it without overlap, deterministically: within an edge, in
    /// (ideal, player id) order, each marker keeps <paramref name="gap"/> from the one before it (their half extents
    /// plus the gap), clamped to [low + half extent, high - half extent]. When a clamp would leave a group
    /// overlapping, the group spreads evenly around its mean instead, clamped to the span. Results come back in the
    /// order of <paramref name="wants"/>.
    /// </summary>
    public static float[] Stack(IReadOnlyList<Want> wants, float gap, float low, float high) {
        var placed = new float[wants.Count];
        var order = Enumerable.Range(0, wants.Count)
            .OrderBy(i => (int) wants[i].Edge)
            .ThenBy(i => wants[i].Ideal)
            .ThenBy(i => wants[i].Player)
            .ToArray();
        for (var start = 0; start < order.Length;) {
            var end = start + 1;
            while (end < order.Length && wants[order[end]].Edge == wants[order[start]].Edge) end++;
            PlaceGroup(wants, order, start, end, gap, low, high, placed);
            start = end;
        }

        return placed;
    }

    /// <summary>One edge's markers, already in (ideal, player id) order: greedy placement, then a spread if a clamp overlapped them.</summary>
    private static void PlaceGroup(IReadOnlyList<Want> wants, int[] order, int start, int end, float gap, float low,
        float high, float[] placed) {
        var count = end - start;
        var span = high - low;
        if (span <= 0f) {
            for (var k = 0; k < count; k++) placed[order[start + k]] = low;
            return;
        }

        var at = new float[count];
        for (var k = 0; k < count; k++) {
            var want = wants[order[start + k]];
            var extent = Math.Min(want.Extent, span);   // a marker wider than the span sits centered, never throws
            at[k] = Math.Clamp(want.Ideal, low + extent / 2f, high - extent / 2f);
        }

        // each marker after the one before it, no closer than the gap; the clamp can push one back over another
        for (var k = 1; k < count; k++) {
            var before = Math.Min(wants[order[start + k - 1]].Extent, span);
            var here = Math.Min(wants[order[start + k]].Extent, span);
            var lowHere = low + here / 2f;
            var highHere = high - here / 2f;
            at[k] = Math.Clamp(Math.Max(at[k], at[k - 1] + (before + here) / 2f + gap), lowHere, highHere);
        }

        var overlapping = false;
        for (var k = 1; k < count && !overlapping; k++) {
            var separation = (wants[order[start + k - 1]].Extent + wants[order[start + k]].Extent) / 2f + gap;
            overlapping = at[k] - at[k - 1] < separation - 1e-4f;
        }

        if (overlapping) Spread(wants, order, start, end, gap, low, high, at);
        for (var k = 0; k < count; k++) placed[order[start + k]] = at[k];
    }

    /// <summary>The group spread evenly around its mean, the whole spread clamped into the span.</summary>
    private static void Spread(IReadOnlyList<Want> wants, int[] order, int start, int end, float gap, float low,
        float high, float[] at) {
        var count = end - start;
        var total = 0f;
        var mean = 0f;
        var span = high - low;
        for (var k = 0; k < count; k++) {
            var want = wants[order[start + k]];
            var extent = Math.Min(want.Extent, span);
            total += want.Extent;
            mean += Math.Clamp(want.Ideal, low + extent / 2f, high - extent / 2f);
        }

        mean /= count;
        total += gap * (count - 1);
        if (total >= span) {
            // more markers than room: spread them evenly, each inside its own half extent
            for (var k = 0; k < count; k++) {
                var extent = Math.Min(wants[order[start + k]].Extent, span);
                var t = (k + 0.5f) / count;
                at[k] = Math.Clamp(low + span * t, low + extent / 2f, high - extent / 2f);
            }

            return;
        }

        var from = Math.Clamp(mean - total / 2f, low, high - total);
        for (var k = 0; k < count; k++) {
            var extent = wants[order[start + k]].Extent;
            at[k] = from + extent / 2f;
            from += extent + gap;
        }
    }

    /// <summary>
    /// One row of markers laid out side by side and centered as a whole around <paramref name="center"/>: one dead
    /// center, two symmetric either side, three left/center/right, each keeping <paramref name="gap"/> from its
    /// neighbours, in player-id order (the row looks the same in every game, whatever order the markers arrive
    /// in). The row is shifted as one to stay inside [low, high], so no marker leaves the span; when it cannot fit,
    /// it spreads evenly across the span instead. Results come back in the order of <paramref name="wants"/>.
    /// </summary>
    public static float[] CenterRow(IReadOnlyList<Want> wants, float center, float gap, float low, float high) {
        var placed = new float[wants.Count];
        if (wants.Count == 0) return placed;
        var span = high - low;
        if (span <= 0f) {
            for (var i = 0; i < placed.Length; i++) placed[i] = low;
            return placed;
        }

        var order = Enumerable.Range(0, wants.Count).OrderBy(i => wants[i].Player).ToArray();
        var extents = new float[order.Length];
        var total = gap * (order.Length - 1);
        for (var k = 0; k < order.Length; k++) {
            extents[k] = Math.Min(wants[order[k]].Extent, span);   // a marker wider than the span never throws
            total += extents[k];
        }

        if (total >= span) {
            // more markers than room: spread them evenly, each inside its own half extent
            for (var k = 0; k < order.Length; k++)
                placed[order[k]] = Math.Clamp(low + span * (k + 0.5f) / order.Length,
                    low + extents[k] / 2f, high - extents[k] / 2f);
            return placed;
        }

        // the row's left edge, shifted as one so its first and last markers stay inside (the ones between follow)
        var at = Math.Clamp(center - total / 2f, low, high - total);
        for (var k = 0; k < order.Length; k++) {
            placed[order[k]] = at + extents[k] / 2f;
            at += extents[k] + gap;
        }

        return placed;
    }

    /// <summary>
    /// The step of a marker's opacity: toward 1 while shown, toward 0 while hidden, a full fade in
    /// <paramref name="fade"/> seconds of unscaled time.
    /// </summary>
    public static float AlphaStep(float alpha, bool shown, float deltaSeconds, float fade = 0.15f) =>
        MoveTowards(alpha, shown ? 1f : 0f, fade > 0f ? deltaSeconds / fade : 1f);

    /// <summary>A smoothed value, frame-rate independent: the fraction 1 - e^(-rate * dt) of the way to the target.</summary>
    public static float Approach(float current, float target, float rate, float deltaSeconds) =>
        current + (target - current) * (1f - MathF.Exp(-rate * deltaSeconds));

    /// <summary>The shortest way around the circle from one angle to another (radians), in (-pi, pi].</summary>
    public static float AngleDelta(float from, float to) {
        var d = (to - from) % (2f * MathF.PI);
        if (d > MathF.PI) d -= 2f * MathF.PI;
        if (d <= -MathF.PI) d += 2f * MathF.PI;
        return d;
    }

    /// <summary>A smoothed angle, turning the short way around (an edge change never spins the arrow).</summary>
    public static float ApproachAngle(float current, float target, float rate, float deltaSeconds) =>
        current + AngleDelta(current, target) * (1f - MathF.Exp(-rate * deltaSeconds));

    /// <summary>MoveTowards, Unity-free: the value no farther than <paramref name="maxDelta"/> from where it starts.</summary>
    public static float MoveTowards(float current, float target, float maxDelta) {
        if (Math.Abs(target - current) <= maxDelta) return target;
        return current + Math.Sign(target - current) * maxDelta;
    }

    /// <summary>
    /// A direction on the game's map (a teammate's map position minus this hero's, in the unified map's units) as the
    /// point where its ray from the viewport's middle leaves the safe rect: map units are square (a map's x and y share
    /// one scale), so the ray is intersected in pixel space (the screen's <paramref name="aspect"/> = width / height
    /// keeps its true slope), against the half extents (0.5 - marginX) x (0.5 - marginY). z 1 (in front of the camera).
    /// A zero, tiny or non-finite direction has no honest way to point, so it returns a NaN point with z 0 and the
    /// caller skips the marker rather than pointing anywhere.
    /// </summary>
    public static (float X, float Y, float Z) MapDirectionToViewport(float dx, float dy, float marginX = 0f,
        float marginY = 0f, float aspect = 1f) {
        if (!float.IsFinite(dx) || !float.IsFinite(dy) || !float.IsFinite(marginX) || !float.IsFinite(marginY) ||
            !float.IsFinite(aspect) || aspect <= 0f) return (float.NaN, float.NaN, 0f);
        var length = (float) Math.Sqrt((double) dx * dx + (double) dy * dy);
        if (!float.IsFinite(length) || length <= 1e-4f) return (float.NaN, float.NaN, 0f);
        var halfX = 0.5f - Math.Clamp(marginX, 0f, 0.45f);
        var halfY = 0.5f - Math.Clamp(marginY, 0f, 0.45f);
        // the ray's time to each edge: a zero component never reaches its edge (infinite), so the other decides
        var t = Math.Min(halfX * aspect / Math.Abs(dx), halfY / Math.Abs(dy));
        return (0.5f + dx * t / aspect, 0.5f + dy * t, 1f);
    }

    /// <summary>
    /// Matches an embedded resource by exact file name (<c>.file</c> suffix or bare file name) so <c>mask.png</c> never
    /// hits <c>map_mask.png</c> when resources are enumerated alphabetically.
    /// </summary>
    public static string? MatchResourceName(IEnumerable<string> resourceNames, string fileName) {
        if (string.IsNullOrEmpty(fileName)) return null;
        var dotSuffix = "." + fileName;
        foreach (var name in resourceNames) {
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(dotSuffix, StringComparison.OrdinalIgnoreCase)) {
                return name;
            }
        }

        return null;
    }

    /// <summary>Whether custom in-map teammate pins should render for the open map.</summary>
    public static bool ShouldShowMapPins(bool mapEnabled, bool alwaysShowMapIcons, bool onlyWithCompass,
        bool viewerHasCompass) =>
        mapEnabled && (alwaysShowMapIcons || (onlyWithCompass && viewerHasCompass));

    /// <summary>Whether the detailed scene map (quick map or zoomed-in world map, not zoomed-out wide map) is open.</summary>
    public static bool IsSceneMapOpen(bool quickMapOpen, bool worldMapOpen, bool worldMapZoomed) =>
        quickMapOpen || (worldMapOpen && worldMapZoomed);

    /// <summary>Whether this client should publish a live <c>PlayerScene</c> update in the current frame.</summary>
    public static bool ShouldSendPlayerScene(bool hasSender, string? sceneName, bool playing, bool transitioning,
        bool nonGameplay) =>
        hasSender && !string.IsNullOrEmpty(sceneName) && playing && !transitioning && !nonGameplay;
}
