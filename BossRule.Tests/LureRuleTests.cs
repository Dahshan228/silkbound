using BossRule;
using Xunit;

namespace BossRule.Tests;

public class LureRuleTests {
    [Fact]
    public void A_lure_out_and_heard_lately_shows() => Assert.True(LureRule.Shows(true, 0f, 0.2f));

    // the fisher's last word (out = false) can be lost: a stream gone quiet for a second hides the lure
    [Fact]
    public void A_lure_not_heard_for_a_second_hides() => Assert.False(LureRule.Shows(true, 0f, 1.1f));

    // kept a moment past its end, so a Blue Angel start that comes after it still finds it
    [Fact]
    public void A_lure_just_ended_still_shows() => Assert.True(LureRule.Shows(false, 0.3f, 0.3f));

    [Fact]
    public void A_lure_ended_half_a_second_ago_hides() => Assert.False(LureRule.Shows(false, 0.6f, 0.6f));

    [Fact]
    public void A_loose_line_sags_by_15_percent_of_its_length() =>
        Assert.Equal((3f, -1.35f, 6f, -1.35f), Round(LureRule.MidPoints(0f, 0f, 9f, 0f, false)));

    [Fact]
    public void A_hooked_line_is_straight() =>
        Assert.Equal((3f, 0f, 6f, 0f), Round(LureRule.MidPoints(0f, 0f, 9f, 0f, true)));

    [Fact]
    public void A_lure_far_off_its_place_snaps_there() =>
        Assert.Equal((10f, 0f), LureRule.Toward(0f, 0f, 10f, 0f, 0.01f));

    [Fact]
    public void A_lure_near_its_place_closes_part_of_the_gap() =>
        Assert.Equal((0.2f, 0f), Round(LureRule.Toward(0f, 0f, 1f, 0f, 0.01f)));

    [Fact]
    public void A_lure_never_passes_its_place() =>
        Assert.Equal((1f, 0f), LureRule.Toward(0f, 0f, 1f, 0f, 1f));

    private static (float, float, float, float) Round((float a, float b, float c, float d) p) =>
        (R(p.a), R(p.b), R(p.c), R(p.d));

    private static (float, float) Round((float a, float b) p) => (R(p.a), R(p.b));

    private static float R(float v) => (float) System.Math.Round(v, 4);
}
