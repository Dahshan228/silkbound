using System;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class FleetRuleTests {
    [Fact]
    public void Ships_take_turns_as_far_apart_as_the_game_has_them() {
        // looked at every tenth of a second for an hour: each ship's passage holds until its next, and none overlaps its own
        var starts = Enumerable.Range(0, 36000).SelectMany(t => Enumerable.Range(0, 7).Select(ship => (T: 5000 + t / 10.0, Ship: ship))).Select(x => {
            var p = FleetRule.Of(x.Ship, 7, x.T, 42);
            Assert.InRange(x.T, p.Start, p.Next);
            Assert.InRange(p.Next - p.Start, 3 + 15 + 5.4, 60);   // up, longest stay and down again
            Assert.InRange(p.Speed, -20, -5);
            Assert.InRange(p.Stay, 10, 15);
            return p.Start;
        }).Distinct().OrderBy(s => s).ToArray();
        var gaps = starts.Zip(starts.Skip(1), (a, b) => b - a).ToArray();
        Assert.All(gaps, g => Assert.InRange(g, 2.5, 9));
        Assert.True(gaps.Max() - gaps.Min() > 5);
    }

    [Fact]
    public void Two_cameras_side_by_side_see_a_ship_at_one_place() {
        Assert.Equal(FleetRule.Place(33, 100), FleetRule.Place(33, 104), 3);
        foreach (var camera in new[] { -30f, 0, 60, 458 }) Assert.InRange(FleetRule.Place(33, camera), camera + 20, camera + 100);
    }
}
