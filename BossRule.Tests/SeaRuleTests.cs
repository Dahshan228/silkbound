using System;
using Xunit;

namespace BossRule.Tests;

public class SeaRuleTests {
    [Fact]
    public void The_clock_goes_by_the_quickest_answer() {
        var clock = new ClockRule();
        Assert.False(clock.Known);
        clock.Answered(10, 13, 502.9);   // held up on its way back by a room loading: 1.4 s off, all there is
        Assert.Equal(504.4, clock.At(13), 6);
        clock.Answered(14, 14.2, 504.1);
        Assert.Equal(504.2, clock.At(14.2), 6);
        for (var i = 0; i < 9; i++) clock.Answered(20 + i, 22 + i, 0);   // the next room's: passed over
        Assert.Equal(520, clock.At(30), 6);
        for (var i = 0; i < 10; i++) clock.Answered(40, 41, 900);   // slow for good: believed in the end
        Assert.Equal(900.5, clock.At(41), 6);
    }

    [Theory]
    [InlineData(1, 3, 12, 12, 3)]
    [InlineData(1, 3, 12, 0.5, 1.5)]
    [InlineData(11, 1, 12, 0.5, 11.5)]   // the short way round, past the loop's end
    [InlineData(0.2, 11.9, 12, 1, 11.9)]
    public void A_swell_goes_the_short_way(double place, double should, double period, double most, double then) =>
        Assert.Equal(then, SeaRule.Toward(place, should, period, most), 6);

    [Theory]
    [InlineData(-16.35)]
    [InlineData(-0.7)]
    [InlineData(101.29)]
    public void Crests_set_ahead_are_the_crests_of_that_time(double z) {
        // the shader's own sums (Custom/OceanWater, game 1.1.33404), its time 37.5 set 4321 s ahead
        const double time = 37.5, ahead = 4321, x = 812.4;
        double Ripple(double depth, double t) => Math.Sin((z * depth + x) * 0.25 + 3 * t);
        double Crest(double offset, double t) => SeaRule.Wrap((x + z * 8 + 5 * t) * 0.03 + offset, 1);
        Assert.Equal(Ripple(0.2, time + ahead), Ripple(SeaRule.Depth(0.2f, 0.25f, 3, (float) z, ahead), time), 3);
        Assert.Equal(Crest(0, time + ahead), Crest(SeaRule.Scroll(0, 0.03f, 5, ahead), time), 3);
    }

    [Fact]
    public void A_strip_at_no_depth_keeps_its_ripple() => Assert.Equal(0.2f, SeaRule.Depth(0.2f, 0.25f, 3, 0, 5));
}
