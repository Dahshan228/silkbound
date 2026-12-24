using System.Collections.Generic;
using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class InOrderTests {
    private static List<string> Take(InOrder<string> order, double now) {
        var taken = new List<string>();
        while (order.TryTake(now, out _, out var item)) taken.Add(item);
        return taken;
    }

    // the moss berry: the +1's packet was lost and came again behind the put-back
    [Fact]
    public void One_sent_later_waits_for_the_one_before_it() {
        var order = new InOrder<string>(1);
        order.Add(2, "put back to 10", 0);
        Assert.Empty(Take(order, 0));
        Assert.True(order.Waiting);
        order.Add(1, "+1", 0.2);
        Assert.Equal(["+1", "put back to 10"], Take(order, 0.2));
        Assert.False(order.Waiting);
    }

    [Fact]
    public void In_order_nothing_waits() {
        var order = new InOrder<string>(1);
        order.Add(1, "a", 0);
        Assert.Equal(["a"], Take(order, 0));
        order.Add(2, "b", 0);
        Assert.Equal(["b"], Take(order, 0));
    }

    [Fact]
    public void One_that_never_comes_holds_the_rest_for_two_seconds_only() {
        var order = new InOrder<string>(1);
        order.Add(3, "c", 0);
        order.Add(4, "d", 1);
        Assert.Empty(Take(order, 1.9));
        Assert.Equal(["c", "d"], Take(order, 2));
        order.Add(2, "late", 5);
        Assert.Equal(["late"], Take(order, 5));
        order.Add(5, "e", 5);
        Assert.Equal(["e"], Take(order, 5));
    }

    // a player's numbers start at their clock: the server takes the first that comes as the start
    [Fact]
    public void Without_a_first_number_the_first_arrival_starts() {
        var order = new InOrder<string>();
        order.Add(900, "a", 0);
        Assert.Equal(["a"], Take(order, 0));
        order.Add(902, "c", 0);
        Assert.Empty(Take(order, 0));
        order.Add(901, "b", 0);
        Assert.Equal(["b", "c"], Take(order, 0));
    }
}