using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class GrabHandoverTests {
    [Theory]
    [InlineData("CanHeroBeGrabbed", null, null, true)]
    [InlineData("CallMethodProper", "HeroController", "CanBeBarnacleGrabbed", true)]
    [InlineData("CallMethodProper", "HeroController", "TakeChompDamage", true)]
    [InlineData("CallMethodProper", "HeroController", "TakeDamage", false)]
    [InlineData("CallMethodProper", "Walker", "CanBeBarnacleGrabbed", false)]
    [InlineData("ListenForJump", null, null, false)]
    public void Finds_grab_checks(string type, string? behaviour, string? method, bool grab) =>
        Assert.Equal(grab, GrabHandover.IsGrabCheck(type, behaviour, method));

    [Theory]
    [InlineData(0.4f, 99f, false)]
    [InlineData(0.5f, 99f, true)]
    [InlineData(0.6f, 1.4f, false)] // they handed it back 1.4 s ago: no ping-pong
    [InlineData(0.6f, 1.5f, true)]
    public void Hands_over_after_half_a_second(float pickedFor, float sinceBack, bool over) =>
        Assert.Equal(over, GrabHandover.HandsOver(pickedFor, sinceBack));

    [Theory]
    [InlineData(1.9f, false, false)]
    [InlineData(2f, false, true)]
    [InlineData(5f, true, false)] // held: never mid-grab
    public void Hands_back_after_two_seconds_unless_held(float notPickedFor, bool held, bool back) =>
        Assert.Equal(back, GrabHandover.HandsBack(notPickedFor, held));
}
