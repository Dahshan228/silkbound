using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class CopyEffectSpeedTests {
    [Fact]
    public void FlightHasItsSpeed() => Assert.Equal((10f, -5f), CopyEffectSpeed.Of(0.25f, -0.125f, 0.025f));

    [Fact]
    public void JumpHasNone() => Assert.Equal((0f, 0f), CopyEffectSpeed.Of(4f, 0f, 0.02f));

    [Fact]
    public void NoTimeOrNoPlaceBeforeHasNone() {
        Assert.Equal((0f, 0f), CopyEffectSpeed.Of(1f, 0f, 0f));
        Assert.Equal((0f, 0f), CopyEffectSpeed.Of(float.NaN, 0f, 0.02f));
    }
}
