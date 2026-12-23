using SSMP.Api.Addon;
using SSMP.Game;
using Xunit;

// (Sea of Sorrow day) Steam 1.1.33339 and Game Pass 1.1.33242 share a save layout: they join; a save change doesn't.
public class GameVersionTests {
    private class Save { public bool a; private int b; }
    private class SaveHotfix { public bool a; private int b; }
    private class SaveChanged { public bool a; private float b; }

    [Fact]
    public void HotfixJoinsSaveChangeOrNewReleaseDoesNot() {
        var key = GameVersion.Make("1.1.33339", typeof(Save));
        Assert.Equal(key, GameVersion.Make("1.1.33242", typeof(SaveHotfix)));
        Assert.NotEqual(key, GameVersion.Make("1.1.33242", typeof(SaveChanged)));
        Assert.NotEqual(key, GameVersion.Make("1.0.30000", typeof(Save)));
        Assert.Equal("1.1", GameVersion.Release(key));
    }

    // The login cuts an addon's version at MaxVersionLength: a longer key lost its save hash there.
    [Theory]
    [InlineData("1.1.33502", "1.1")]
    [InlineData("1.10.33502", "1.10")]
    [InlineData("10.10.33502", "10.10")]
    [InlineData("1.1", "1.1")]
    public void KeySurvivesTheLoginWithItsSaveHash(string appVersion, string release) {
        var key = GameVersion.Make(appVersion, typeof(Save));
        var changed = GameVersion.Make(appVersion, typeof(SaveChanged));
        Assert.InRange(key.Length, release.Length + 1, Addon.MaxVersionLength);
        Assert.NotEqual(key, changed);
        Assert.Equal(release, GameVersion.Release(key));
    }
}
