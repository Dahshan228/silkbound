using SSMP.Game.Client.Skin;
using Xunit;

namespace SSMP.Tests;

// (Silkbound, 2026-11-24 request) a dress colour per player, sent as a skin id every game turns into the hero's hue
public class DressColorsTests {
    [Fact]
    public void Each_colour_travels_as_a_skin_id_and_comes_back_as_its_hue() {
        for (var i = 1; i < DressColors.All.Length; i++) {
            Assert.Equal(DressColors.All[i].Hue, DressColors.Hue(DressColors.SkinId(i)));
        }
    }

    [Fact]
    public void Red_is_the_games_own_skin() {
        Assert.Equal(0, DressColors.SkinId(0));
        Assert.Null(DressColors.Hue(0));
    }

    [Fact]
    public void A_skin_from_a_folder_is_no_dress_colour() {
        Assert.Null(DressColors.Hue(1));
        Assert.Null(DressColors.Hue(DressColors.FirstSkinId));
        Assert.Null(DressColors.Hue((byte) (DressColors.FirstSkinId + DressColors.All.Length)));
    }

    [Fact]
    public void The_button_goes_round_the_colours() {
        Assert.Equal(1, DressColors.Next(0));
        Assert.Equal(0, DressColors.Next(DressColors.All.Length - 1));
        Assert.Equal("Red", DressColors.Name(99));
    }
}
