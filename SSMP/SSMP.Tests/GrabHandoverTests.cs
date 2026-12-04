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
    [InlineData(0.4f, 99f, false, false)]
    [InlineData(0.5f, 99f, false, true)]
    [InlineData(0.6f, 1.4f, false, false)] // they handed it back 1.4 s ago: no ping-pong
    [InlineData(0.6f, 1.5f, false, true)]
    [InlineData(5f, 99f, true, false)] // the host's hero held: never mid-grab
    public void Hands_over_after_half_a_second_unless_held(float pickedFor, float sinceBack, bool held, bool over) =>
        Assert.Equal(over, GrabHandover.HandsOver(pickedFor, sinceBack, held));

    // a runner that left while its hero was held (died, quit): the game taking it over starts it afresh, as entering
    // its grab state ran that grab on the taker's own hero (the barnacle's Kill Hornet killed the host)
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Starts_over_when_its_runner_was_held(bool grabCapable, bool runnerHeld, bool fresh) =>
        Assert.Equal(fresh, GrabHandover.StartsOver(grabCapable, runnerHeld));

    [Theory]
    [InlineData(1.9f, false, false)]
    [InlineData(2f, false, true)]
    [InlineData(5f, true, false)] // held: never mid-grab
    public void Hands_back_after_two_seconds_unless_held(float notPickedFor, bool held, bool back) =>
        Assert.Equal(back, GrabHandover.HandsBack(notPickedFor, held));
}
