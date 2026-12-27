using SSMP.Networking.Matchmaking.Protocol;
using SSMP.Ui.Component;
using SSMP.Ui.GameMenu;
using Xunit;

namespace SSMP.Tests;

public class MenuChoicesTests {
    [Fact]
    public void Steam_is_offered_only_with_Steam() {
        Assert.Equal(new[] { HostVia.InviteCode, HostVia.Steam, HostVia.Ip }, MenuChoices.Connections(steam: true));
        Assert.Equal(new[] { HostVia.InviteCode, HostVia.Ip }, MenuChoices.Connections(steam: false));
    }

    [Fact]
    public void Connection_names() {
        Assert.Equal("Invite code", MenuChoices.Name(HostVia.InviteCode));
        Assert.Equal("Steam", MenuChoices.Name(HostVia.Steam));
        Assert.Equal("IP", MenuChoices.Name(HostVia.Ip));
    }

    [Fact]
    public void Lobby_choices_per_connection() {
        Assert.Equal(new[] { LobbyVisibility.Private, LobbyVisibility.Public }, MenuChoices.Lobbies(HostVia.InviteCode));
        Assert.Equal(
            new[] { LobbyVisibility.Private, LobbyVisibility.FriendsOnly, LobbyVisibility.Public },
            MenuChoices.Lobbies(HostVia.Steam)
        );
        Assert.Empty(MenuChoices.Lobbies(HostVia.Ip));
    }

    [Fact]
    public void Lobby_defaults_are_todays() {
        Assert.Equal(
            LobbyVisibility.Private,
            MenuChoices.Lobbies(HostVia.InviteCode)[MenuChoices.DefaultLobby(HostVia.InviteCode)]
        );
        Assert.Equal(
            LobbyVisibility.FriendsOnly,
            MenuChoices.Lobbies(HostVia.Steam)[MenuChoices.DefaultLobby(HostVia.Steam)]
        );
    }

    [Fact]
    public void Lobby_names() {
        Assert.Equal("Private", MenuChoices.Name(LobbyVisibility.Private));
        Assert.Equal("Friends", MenuChoices.Name(LobbyVisibility.FriendsOnly));
        Assert.Equal("Public", MenuChoices.Name(LobbyVisibility.Public));
    }

    [Fact]
    public void A_public_game_row_says_its_kind() {
        Assert.Equal(
            "Hornet's game · Invite code",
            MenuChoices.LobbyRow(new PublicLobbyInfo("1.2.3.4:5", "Hornet's game", PublicLobbyType.Matchmaking, "K7QX"))
        );
        Assert.Equal(
            "Hornet's game · Steam",
            MenuChoices.LobbyRow(new PublicLobbyInfo("765", "Hornet's game", PublicLobbyType.Steam, ""))
        );
    }

    [Fact]
    public void Waiting_room_code_row() {
        Assert.Equal(("Invite code", "K7QX-82MD"), MenuChoices.WaitingRoomCode("K7QX-82MD", HostVia.InviteCode, 0, shown: true));
        // a friend who joined with the code
        Assert.Equal(("Invite code", "K7QX-82MD"), MenuChoices.WaitingRoomCode("K7QX-82MD", null, 0, shown: true));
        Assert.Equal(("Steam", "Invite friends"), MenuChoices.WaitingRoomCode(null, HostVia.Steam, 0, shown: false));
        Assert.Equal(("Port", "26960"), MenuChoices.WaitingRoomCode(null, HostVia.Ip, 26960, shown: false));
        // a friend who joined by IP or through Steam
        Assert.Null(MenuChoices.WaitingRoomCode(null, null, 0, shown: true));
    }

    [Fact]
    public void Waiting_room_code_hidden_until_shown() =>
        Assert.Equal(("Invite code", "Hidden"), MenuChoices.WaitingRoomCode("K7QX-82MD", HostVia.InviteCode, 0, shown: false));

    [Fact]
    public void Pause_code_row_for_an_invite_code_host_only() {
        Assert.Equal("Invite code: Hidden", MenuChoices.PauseCode(HostVia.InviteCode, "K7QX-82MD", shown: false));
        Assert.Equal("Invite code: K7QX-82MD", MenuChoices.PauseCode(HostVia.InviteCode, "K7QX-82MD", shown: true));
        // a friend who joined with the code, a Steam or IP host, a lobby not made yet
        Assert.Null(MenuChoices.PauseCode(null, "K7QX-82MD", shown: true));
        Assert.Equal("Invite friends", MenuChoices.PauseCode(HostVia.Steam, null, shown: true));
        Assert.Null(MenuChoices.PauseCode(HostVia.Ip, null, shown: true));
        Assert.Null(MenuChoices.PauseCode(HostVia.InviteCode, null, shown: true));
    }

    [Fact]
    public void Status_lines() {
        Assert.Equal("Press Start when everyone is here", MenuChoices.StatusLine(isHost: true));
        Assert.Equal("Waiting for the host to start", MenuChoices.StatusLine(isHost: false));
    }

    [Fact]
    public void Code_is_trimmed() => Assert.Equal("K7QX-82MD", MenuChoices.CleanCode(" K7QX-82MD\r\n"));

    [Fact]
    public void Name_and_port_characters() {
        Assert.True(MenuChoices.NameChar('a'));
        Assert.True(MenuChoices.NameChar('7'));
        Assert.False(MenuChoices.NameChar(' '));
        Assert.False(MenuChoices.NameChar('-'));
        Assert.True(MenuChoices.PortChar('2'));
        Assert.False(MenuChoices.PortChar('a'));
    }
}
