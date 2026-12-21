using System;
using Xunit;
using static BossRule.TeammateIndicatorLayout;

namespace BossRule.Tests;

public class TeammateIndicatorLayoutTests {
    private const float Eps = 1e-4f;

    private static Want On(Edge edge, float ideal, ushort player, float extent = 0.05f) =>
        new(edge, ideal, player, extent);

    [Fact]
    public void A_point_in_front_and_inside_is_in_view() {
        Assert.True(InView(0.5f, 0.5f, 1f));
        Assert.True(InView(0f, 1f, 0.1f));      // the edges themselves are in view
        Assert.False(InView(0.5f, 0.5f, 0f));   // behind the camera
        Assert.False(InView(0.5f, 0.5f, -1f));
        Assert.False(InView(-0.01f, 0.5f, 1f));
        Assert.False(InView(1.01f, 0.5f, 1f));
        Assert.False(InView(0.5f, -0.01f, 1f));
        Assert.False(InView(0.5f, 1.01f, 1f));
    }

    [Fact]
    public void Behind_the_camera_always_shows() => Assert.True(ShouldShow(false, 0.5f, 0.5f, -2f));

    [Fact]
    public void Hysteresis_keeps_a_marker_at_an_edge_without_flicker() {
        // off screen: begins
        Assert.True(ShouldShow(false, -0.01f, 0.5f, 1f));
        Assert.True(ShouldShow(false, 1.01f, 0.5f, 1f));
        Assert.True(ShouldShow(false, 0.5f, -0.01f, 1f));
        // just inside the band, still hidden: does not begin
        Assert.False(ShouldShow(false, 0.01f, 0.5f, 1f));
        // shown, inside the band (0.01 < h): keeps
        Assert.True(ShouldShow(true, 0.01f, 0.5f, 1f));
        Assert.True(ShouldShow(true, 0.5f, 0.99f, 1f));
        // shown, well inside: hides
        Assert.False(ShouldShow(true, 0.5f, 0.5f, 1f));
        Assert.False(ShouldShow(true, 0.5f, 0.98f, 1f));
    }

    [Fact]
    public void Each_edge_and_diagonal_picks_its_edge() {
        Assert.Equal(Edge.Left, DominantEdge(0.1f, 0.5f));
        Assert.Equal(Edge.Right, DominantEdge(0.9f, 0.5f));
        Assert.Equal(Edge.Top, DominantEdge(0.5f, 0.9f));
        Assert.Equal(Edge.Bottom, DominantEdge(0.5f, 0.1f));
        // corners: the wider offset wins; a tie goes to left/right, so a corner is stable
        Assert.Equal(Edge.Left, DominantEdge(0.1f, 0.1f));
        Assert.Equal(Edge.Right, DominantEdge(0.9f, 0.9f));
        Assert.Equal(Edge.Left, DominantEdge(0.2f, 0.8f));
        Assert.Equal(Edge.Top, DominantEdge(0.3f, 0.9f));
        Assert.Equal(Edge.Bottom, DominantEdge(0.7f, 0.1f));
    }

    [Fact]
    public void Arrow_angles_point_outward_and_are_true_on_diagonals() {
        Assert.Equal(0f, ArrowAngle(1f, 0f, 1920f, 1080f), 3);
        Assert.Equal(MathF.PI / 2f, ArrowAngle(0f, 1f, 1920f, 1080f), 3);
        Assert.Equal(MathF.PI, ArrowAngle(-1f, 0f, 1920f, 1080f), 3);
        Assert.Equal(-MathF.PI / 2f, ArrowAngle(0f, -1f, 1920f, 1080f), 3);
        // up-right is positive, down-right negative, and the screen's aspect widens the lean
        Assert.True(ArrowAngle(1f, 1f, 1920f, 1080f) > 0f);
        Assert.True(ArrowAngle(1f, -1f, 1920f, 1080f) < 0f);
        Assert.True(ArrowAngle(1f, 1f, 1920f, 1080f) < ArrowAngle(1f, 1f, 1080f, 1080f));
        Assert.Equal(MathF.PI, OutwardAngle(Edge.Left), 3);
        Assert.Equal(0f, OutwardAngle(Edge.Right), 3);
        Assert.Equal(MathF.PI / 2f, OutwardAngle(Edge.Top), 3);
        Assert.Equal(-MathF.PI / 2f, OutwardAngle(Edge.Bottom), 3);
    }

    [Fact]
    public void Margins_keep_half_an_extent_inside() {
        Assert.Equal(0.05f, Margin(96f, 1920f), 3);
        Assert.Equal(0.05f, Margin(54f, 1080f), 3);
        Assert.Equal(0.45f, Margin(2000f, 1080f), 3);   // capped
        Assert.Equal(0f, Margin(10f, 0f), 3);
    }

    [Fact]
    public void Anchor_clamps_into_the_safe_area_and_splits_by_edge() {
        var (along, across) = Anchor(Edge.Left, -0.2f, 1.3f, 0.05f, 0.07f);
        Assert.Equal(0.05f, across, 3);
        Assert.Equal(0.93f, along, 3);
        var (x, y) = Point(Edge.Left, along, across);
        Assert.Equal(across, x, 3);
        Assert.Equal(along, y, 3);
        var (tx, ty) = Point(Edge.Top, 0.2f, 0.9f);
        Assert.Equal(0.2f, tx, 3);
        Assert.Equal(0.9f, ty, 3);
    }

    [Fact]
    public void Two_markers_on_one_edge_do_not_overlap() {
        var wants = new[] { On(Edge.Right, 0.5f, 1), On(Edge.Right, 0.5f, 2) };
        var at = Stack(wants, 0.01f, 0f, 1f);
        Assert.Equal(0.5f, at[0], 3);          // the first stays at its ideal
        Assert.Equal(0.56f, at[1], 3);         // the second gives way
        Assert.True(at[1] - at[0] >= 0.06f - Eps);
    }

    [Fact]
    public void Three_markers_on_one_edge_do_not_overlap() {
        var wants = new[] { On(Edge.Left, 0.5f, 1), On(Edge.Left, 0.5f, 2), On(Edge.Left, 0.5f, 3) };
        var at = Stack(wants, 0.01f, 0f, 1f);
        Assert.Equal(0.5f, at[0], 3);
        Assert.Equal(0.56f, at[1], 3);
        Assert.Equal(0.62f, at[2], 3);
    }

    [Fact]
    public void A_clamp_at_the_span_spreads_the_group_evenly() {
        var wants = new[] { On(Edge.Top, 0.95f, 1), On(Edge.Top, 0.97f, 2), On(Edge.Top, 0.99f, 3) };
        var at = Stack(wants, 0.01f, 0.02f, 0.98f);
        // all three would sit at the high clamp: they spread evenly around their mean instead
        Assert.True(at[1] - at[0] >= 0.06f - Eps);
        Assert.True(at[2] - at[1] >= 0.06f - Eps);
        Assert.True(at[0] >= 0.02f + 0.025f - Eps);
        Assert.True(at[2] <= 0.98f - 0.025f + Eps);
        Assert.Equal(0.895f, at[1], 3);
    }

    [Fact]
    public void Same_ideal_stacks_by_player_id_whatever_the_input_order() {
        var a = new[] { On(Edge.Right, 0.5f, 7), On(Edge.Right, 0.5f, 3) };
        var b = new[] { On(Edge.Right, 0.5f, 3), On(Edge.Right, 0.5f, 7) };
        var atA = Stack(a, 0.01f, 0f, 1f);
        var atB = Stack(b, 0.01f, 0f, 1f);
        Assert.Equal(0.5f, atA[1], 3);    // player 3 first
        Assert.Equal(0.56f, atA[0], 3);   // player 7 after it
        Assert.Equal(atB[1], atA[0], 3);  // the same by player, whichever the order
        Assert.Equal(atB[0], atA[1], 3);
    }

    [Fact]
    public void Different_edges_stack_independently() {
        var wants = new[] { On(Edge.Left, 0.5f, 1), On(Edge.Right, 0.5f, 2), On(Edge.Top, 0.5f, 3) };
        var at = Stack(wants, 0.01f, 0f, 1f);
        Assert.All(at, coordinate => Assert.Equal(0.5f, coordinate, 3));
    }

    [Fact]
    public void Every_marker_stays_inside_the_safe_span() {
        var wants = new[] {
            On(Edge.Bottom, 0.001f, 9, 0.04f), On(Edge.Bottom, 0.999f, 10, 0.08f), On(Edge.Bottom, 0.5f, 11, 0.06f)
        };
        const float low = 0.03f, high = 0.97f;
        var at = Stack(wants, 0.008f, low, high);
        for (var i = 0; i < wants.Length; i++) {
            Assert.True(at[i] >= low + wants[i].Extent / 2f - Eps);
            Assert.True(at[i] <= high - wants[i].Extent / 2f + Eps);
        }
    }

    [Fact]
    public void An_extent_wider_than_the_span_does_not_throw() {
        // ultra-narrow safe span: every marker is wider than the room, so it is clamped to the middle
        var wants = new[] { On(Edge.Right, 0.5f, 1, 0.3f), On(Edge.Right, 0.6f, 2, 0.4f) };
        var at = Stack(wants, 0.01f, 0.4f, 0.6f);
        Assert.All(at, coordinate => Assert.True(coordinate is >= 0.4f - Eps and <= 0.6f + Eps));
    }

    [Fact]
    public void An_overflowing_group_stays_inside_the_span() {
        // extents plus gaps exceed the span: the group spreads evenly instead of marching past high
        var wants = new[] { On(Edge.Left, 0.5f, 1, 0.4f), On(Edge.Left, 0.5f, 2, 0.4f), On(Edge.Left, 0.5f, 3, 0.4f) };
        const float low = 0.1f, high = 0.9f;
        var at = Stack(wants, 0.01f, low, high);
        for (var i = 0; i < wants.Length; i++) {
            Assert.True(at[i] >= low + wants[i].Extent / 2f - Eps);
            Assert.True(at[i] <= high - wants[i].Extent / 2f + Eps);
        }
    }

    [Fact]
    public void Alpha_fades_in_and_out_over_its_time() {
        Assert.Equal(0.5f, AlphaStep(0f, true, 0.075f), 3);
        Assert.Equal(1f, AlphaStep(0.9f, true, 0.1f), 3);
        Assert.Equal(0f, AlphaStep(1f, false, 0.5f), 3);
        Assert.Equal(0f, AlphaStep(0f, false, 0.1f), 3);
        Assert.Equal(0.2f, AlphaStep(0.2f, true, 0f), 3);   // a frozen frame moves nothing
    }

    [Fact]
    public void Approach_is_frame_rate_independent() {
        var once = Approach(0f, 1f, 10f, 0.2f);
        var twice = Approach(Approach(0f, 1f, 10f, 0.1f), 1f, 10f, 0.1f);
        Assert.Equal(once, twice, 3);
        Assert.True(once is > 0f and < 1f);
        Assert.Equal(1f, Approach(0.999f, 1f, 1000f, 1f), 3);
    }

    [Fact]
    public void A_map_direction_hits_the_safe_rect_on_its_true_ray() {
        const float aspect = 16f / 9f;
        // dead ahead horizontally: dead centre vertically on the right edge, whatever the aspect
        var east = MapDirectionToViewport(1.38f, 0f, 0f, 0f, aspect);
        Assert.Equal(1f, east.X, 3);
        Assert.Equal(0.5f, east.Y, 3);
        Assert.Equal(1f, east.Z, 3);
        // the log's slope (dy/dx = 0.49): the right edge at a proportional height, never slammed into the corner
        var diagonal = MapDirectionToViewport(1.38f, 0.68f, 0f, 0f, aspect);
        Assert.Equal(1f, diagonal.X, 3);
        Assert.Equal(0.5f + 0.68f * (0.5f * aspect / 1.38f), diagonal.Y, 3);
        Assert.True(diagonal.Y < 0.96f);
        Assert.True(diagonal.Y > 0.5f);
        // steep: the top edge, proportional across
        var steep = MapDirectionToViewport(0.2f, 2f, 0f, 0f, aspect);
        Assert.Equal(1f, steep.Y, 3);
        Assert.Equal(0.5f + 0.2f * (0.5f / 2f) / aspect, steep.X, 3);
        Assert.True(steep.X < 0.6f);
    }

    [Fact]
    public void A_map_direction_keeps_the_safe_margins() {
        var east = MapDirectionToViewport(3f, 0f, 0.1f, 0.05f, 2f);
        Assert.Equal(0.9f, east.X, 3);
        Assert.Equal(0.5f, east.Y, 3);
        // a diagonal the margins cut stays inside the rect
        var ne = MapDirectionToViewport(1f, 1f, 0.1f, 0.05f, 1f);
        Assert.True(ne.X <= 0.9f + Eps && ne.Y <= 0.95f + Eps);
        Assert.True(ne.X >= 0.5f && ne.Y >= 0.5f);
    }

    [Fact]
    public void Every_quadrant_projects_to_its_own_edge() {
        const float aspect = 16f / 9f;
        var upRight = MapDirectionToViewport(1f, 0.5f, 0f, 0f, aspect);
        var upLeft = MapDirectionToViewport(-1f, 0.5f, 0f, 0f, aspect);
        var downRight = MapDirectionToViewport(1f, -0.5f, 0f, 0f, aspect);
        var downLeft = MapDirectionToViewport(-1f, -0.5f, 0f, 0f, aspect);
        Assert.Equal(1f, upRight.X, 3);
        Assert.Equal(0f, upLeft.X, 3);
        Assert.Equal(upRight.Y, upLeft.Y, 3);          // mirrored across, the same height
        Assert.Equal(upRight.Y, 1f - downRight.Y, 3);  // mirrored down, the same distance from the middle
        Assert.Equal(downRight.Y, downLeft.Y, 3);
        Assert.Equal(Edge.Right, DominantEdge(upRight.X, upRight.Y));
        Assert.Equal(Edge.Left, DominantEdge(upLeft.X, upLeft.Y));
        var steepDown = MapDirectionToViewport(0.2f, -2f, 0f, 0f, aspect);
        Assert.Equal(Edge.Bottom, DominantEdge(steepDown.X, steepDown.Y));
    }

    [Fact]
    public void A_square_picture_puts_the_diagonal_on_the_corner_and_a_wide_one_along_the_top() {
        var square = MapDirectionToViewport(1f, 1f, 0f, 0f, 1f);
        Assert.Equal(1f, square.X, 3);
        Assert.Equal(1f, square.Y, 3);
        var wide = MapDirectionToViewport(1f, 1f, 0f, 0f, 16f / 9f);
        Assert.Equal(1f, wide.Y, 3);
        Assert.Equal(0.5f + 0.5f / (16f / 9f), wide.X, 3);
        Assert.True(wide.X < 1f);
    }

    [Fact]
    public void A_map_direction_keeps_its_true_angle() {
        const float w = 1920f, h = 1080f;
        (float Dx, float Dy)[] dirs = { (1.38f, 0.68f), (-1f, 0.5f), (0.2f, 2f), (-3f, -1f), (1f, 0f) };
        foreach (var (dx, dy) in dirs) {
            var (x, y, _) = MapDirectionToViewport(dx, dy, 0f, 0f, w / h);
            Assert.Equal(MathF.Atan2(dy, dx), ArrowAngle(x - 0.5f, y - 0.5f, w, h), 3);
        }
    }

    [Fact]
    public void A_zero_or_non_finite_map_direction_is_skipped() {
        (float Dx, float Dy)[] bad = {
            (0f, 0f), (1e-6f, -1e-6f), (float.NaN, 1f), (1f, float.PositiveInfinity), (float.NegativeInfinity, 0f)
        };
        foreach (var (dx, dy) in bad) {
            var at = MapDirectionToViewport(dx, dy);
            Assert.False(float.IsFinite(at.X));
            Assert.False(float.IsFinite(at.Y));
            Assert.Equal(0f, at.Z, 3);
        }
    }

    [Fact]
    public void A_map_direction_feeds_the_edge_and_arrow() {
        var east = MapDirectionToViewport(1f, 0f);
        Assert.Equal(Edge.Right, DominantEdge(east.X, east.Y));
        Assert.Equal(0f, ArrowAngle(east.X - 0.5f, east.Y - 0.5f, 1920f, 1080f), 3);
        var north = MapDirectionToViewport(0f, 1f);
        Assert.Equal(Edge.Top, DominantEdge(north.X, north.Y));
        Assert.Equal(MathF.PI / 2f, ArrowAngle(north.X - 0.5f, north.Y - 0.5f, 1920f, 1080f), 3);
        var south = MapDirectionToViewport(0f, -1f);
        Assert.Equal(Edge.Bottom, DominantEdge(south.X, south.Y));
        Assert.Equal(-MathF.PI / 2f, ArrowAngle(south.X - 0.5f, south.Y - 0.5f, 1920f, 1080f), 3);
        var southWest = MapDirectionToViewport(-1f, -1f);
        Assert.Equal(Edge.Left, DominantEdge(southWest.X, southWest.Y));
        Assert.Equal(-3f * MathF.PI / 4f, ArrowAngle(southWest.X - 0.5f, southWest.Y - 0.5f, 1080f, 1080f), 3);
    }

    [Fact]
    public void An_on_screen_exit_pins_to_its_gate_edge_at_the_doorways_coordinate() {
        var left = Pinned(Edge.Left, 0.3f, 0.7f);
        Assert.Equal(0f, left.X, 3);
        Assert.Equal(0.7f, left.Y, 3);
        var right = Pinned(Edge.Right, 0.3f, 0.7f);
        Assert.Equal(1f, right.X, 3);
        Assert.Equal(0.7f, right.Y, 3);
        var top = Pinned(Edge.Top, 0.3f, 0.7f);
        Assert.Equal(0.3f, top.X, 3);
        Assert.Equal(1f, top.Y, 3);
        var bottom = Pinned(Edge.Bottom, 0.3f, 0.7f);
        Assert.Equal(0.3f, bottom.X, 3);
        Assert.Equal(0f, bottom.Y, 3);
        // the pinned point reads back as that same edge, so the marker sits there and points straight outward
        Assert.Equal(Edge.Left, DominantEdge(left.X, left.Y));
        Assert.Equal(Edge.Right, DominantEdge(right.X, right.Y));
        Assert.Equal(Edge.Top, DominantEdge(top.X, top.Y));
        Assert.Equal(Edge.Bottom, DominantEdge(bottom.X, bottom.Y));
    }

    [Fact]
    public void One_two_or_three_door_markers_center_symmetrically() {
        // one: dead centre on the doorway
        var one = CenterRow(new[] { On(Edge.Bottom, 0f, 1) }, 0.5f, 0.01f, 0f, 1f);
        Assert.Equal(0.5f, one[0], 3);
        // two: symmetric around it, separated with no overlap
        var two = CenterRow(new[] { On(Edge.Bottom, 0f, 2), On(Edge.Bottom, 0f, 1) }, 0.5f, 0.01f, 0f, 1f);
        Assert.Equal(0.47f, two[1], 3);   // by input order: player 1 left, player 2 right
        Assert.Equal(0.53f, two[0], 3);
        Assert.Equal(0.5f, (two[0] + two[1]) / 2f, 3);
        Assert.True(Math.Abs(two[1] - two[0]) >= 0.05f + 0.01f - Eps);
        // three: left, centre, right
        var three = CenterRow(new[] { On(Edge.Bottom, 0f, 1), On(Edge.Bottom, 0f, 2), On(Edge.Bottom, 0f, 3) },
            0.5f, 0.01f, 0f, 1f);
        Assert.Equal(0.44f, three[0], 3);
        Assert.Equal(0.5f, three[1], 3);
        Assert.Equal(0.56f, three[2], 3);
    }

    [Fact]
    public void A_door_row_near_an_edge_stays_inside_the_span() {
        const float half = 0.025f;
        var left = CenterRow(new[] { On(Edge.Bottom, 0f, 1), On(Edge.Bottom, 0f, 2) }, 0.01f, 0.01f, 0f, 1f);
        Assert.Equal(half, left[0], 3);
        Assert.Equal(0.085f, left[1], 3);
        var right = CenterRow(new[] { On(Edge.Bottom, 0f, 1), On(Edge.Bottom, 0f, 2) }, 0.99f, 0.01f, 0f, 1f);
        Assert.Equal(1f - 0.085f, right[0], 3);
        Assert.Equal(1f - half, right[1], 3);
        // wider extents: every marker keeps its own half extent inside
        var wide = CenterRow(new[] { On(Edge.Bottom, 0f, 1, 0.3f), On(Edge.Bottom, 0f, 2, 0.3f) }, 0.02f, 0.01f, 0f, 1f);
        Assert.True(wide[0] >= 0.15f - Eps && wide[1] <= 0.85f + Eps);
    }

    [Fact]
    public void Angles_turn_the_short_way() {
        Assert.Equal(0.283f, AngleDelta(3f, -3f), 3);
        Assert.Equal(-0.283f, AngleDelta(-3f, 3f), 3);
        var turned = ApproachAngle(3f, -3f, 10f, 0.1f);
        Assert.True(turned > 3f);   // through pi, not down through 0
    }

    [Fact]
    public void Resource_matching_does_not_collide_mask_with_map_mask() {
        var resources = new[] {
            "BossRule.Assets.Indicators.dress.png",
            "BossRule.Assets.Indicators.map_dress.png",
            "BossRule.Assets.Indicators.map_mask.png",
            "BossRule.Assets.Indicators.mask.png"
        };
        Assert.Equal("BossRule.Assets.Indicators.mask.png", MatchResourceName(resources, "mask.png"));
        Assert.Equal("BossRule.Assets.Indicators.map_mask.png", MatchResourceName(resources, "map_mask.png"));
        Assert.Equal("BossRule.Assets.Indicators.dress.png", MatchResourceName(resources, "dress.png"));
        Assert.Equal("BossRule.Assets.Indicators.map_dress.png", MatchResourceName(resources, "map_dress.png"));
        Assert.Null(MatchResourceName(resources, "missing.png"));
    }

    [Fact]
    public void Map_pins_respect_indicator_mode_and_server_compass_rules() {
        Assert.False(ShouldShowMapPins(false, true, true, true));
        Assert.True(ShouldShowMapPins(true, true, true, false));
        Assert.True(ShouldShowMapPins(true, false, true, true));
        Assert.False(ShouldShowMapPins(true, false, true, false));
        Assert.False(ShouldShowMapPins(true, false, false, true));
    }

    [Fact]
    public void Wide_map_zoomed_out_hides_pins_while_quick_map_and_zoomed_world_map_show() {
        Assert.False(IsSceneMapOpen(false, false, false));
        Assert.False(IsSceneMapOpen(false, true, false));
        Assert.True(IsSceneMapOpen(false, true, true));
        Assert.True(IsSceneMapOpen(true, false, false));
    }

    [Fact]
    public void Player_scene_only_sends_during_live_gameplay() {
        Assert.True(ShouldSendPlayerScene(true, "Bone_01", true, false, false));
        Assert.False(ShouldSendPlayerScene(false, "Bone_01", true, false, false));
        Assert.False(ShouldSendPlayerScene(true, "", true, false, false));
        Assert.False(ShouldSendPlayerScene(true, "Menu_Title", true, false, true));
        Assert.False(ShouldSendPlayerScene(true, "Bone_01", false, false, false));
        Assert.False(ShouldSendPlayerScene(true, "Bone_01", true, true, false));
    }
}
