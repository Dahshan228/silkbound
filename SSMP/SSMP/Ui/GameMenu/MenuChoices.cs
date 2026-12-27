using System.Linq;
using SSMP.Networking.Matchmaking.Protocol;
using SSMP.Ui.Component;

namespace SSMP.Ui.GameMenu;

/// <summary>(Silkbound) How a host lets the others in: the multiplayer menu's Connection choice.</summary>
internal enum HostVia {
    InviteCode,
    Steam,
    Ip
}

/// <summary>
/// (Silkbound) The game-style multiplayer menu's choices and texts, apart from Unity so they are unit tested.
/// </summary>
internal static class MenuChoices {
    /// <summary>The Connection choices: Steam only when Steam is up.</summary>
    public static HostVia[] Connections(bool steam) =>
        steam ? [HostVia.InviteCode, HostVia.Steam, HostVia.Ip] : [HostVia.InviteCode, HostVia.Ip];

    public static string Name(HostVia via) => via switch {
        HostVia.InviteCode => "Invite code",
        HostVia.Steam => "Steam",
        _ => "IP"
    };

    /// <summary>The Lobby choices for a connection: Friends is Steam's alone; an IP host has none.</summary>
    public static LobbyVisibility[] Lobbies(HostVia via) => via switch {
        HostVia.InviteCode => [LobbyVisibility.Private, LobbyVisibility.Public],
        HostVia.Steam => [LobbyVisibility.Private, LobbyVisibility.FriendsOnly, LobbyVisibility.Public],
        _ => []
    };

    /// <summary>Where the Lobby choice starts: the old panel's default for that kind of lobby.</summary>
    public static int DefaultLobby(HostVia via) => via switch {
        HostVia.InviteCode => System.Array.IndexOf(Lobbies(via), LobbyVisibilityDefault.For(PublicLobbyType.Matchmaking)),
        HostVia.Steam => System.Array.IndexOf(Lobbies(via), LobbyVisibilityDefault.For(PublicLobbyType.Steam)),
        _ => 0
    };

    public static string Name(LobbyVisibility visibility) => visibility switch {
        LobbyVisibility.Private => "Private",
        LobbyVisibility.FriendsOnly => "Friends",
        _ => "Public"
    };

    /// <summary>A row of the public games list: the lobby's name and how it is joined.</summary>
    public static string LobbyRow(PublicLobbyInfo lobby) =>
        $"{lobby.Name} · {(lobby.LobbyType == PublicLobbyType.Steam ? "Steam" : "Invite code")}";

    /// <summary>
    /// The waiting room's code row: the invite code for whoever has it (the host, or a friend who joined with it), a Steam
    /// host's button to invite friends, an IP host's port; none for a friend who joined by IP or through Steam. (Silkbound)
    /// The invite code reads "Hidden" until shown (a stream should not show it).
    /// </summary>
    public static (string Label, string Value)? WaitingRoomCode(string? inviteCode, HostVia? hostedVia, int hostedPort, bool shown) {
        if (!string.IsNullOrEmpty(inviteCode)) return ("Invite code", shown ? inviteCode! : HiddenCode);
        return hostedVia switch {
            HostVia.Steam => ("Steam", InviteFriends),
            HostVia.Ip => ("Port", hostedPort.ToString()),
            _ => null
        };
    }

    /// <summary>
    /// (Silkbound) The pause menu's row for a host: the invite code ("Hidden" until shown), or a Steam host's button to
    /// invite friends (typing /invite in the chat was the only way), else none.
    /// </summary>
    public static string? PauseCode(HostVia? hostedVia, string? inviteCode, bool shown) =>
        hostedVia == HostVia.InviteCode && !string.IsNullOrEmpty(inviteCode)
            ? $"Invite code: {(shown ? inviteCode : HiddenCode)}"
            : hostedVia == HostVia.Steam ? InviteFriends : null;

    private const string InviteFriends = "Invite friends";

    private const string HiddenCode = "Hidden";

    public static string StatusLine(bool isHost) =>
        isHost ? "Press Start when everyone is here" : "Waiting for the host to start";

    /// <summary>A typed or pasted invite code without the spaces and line breaks a chat app adds around it.</summary>
    public static string CleanCode(string typed) => typed.Trim();

    /// <summary>A name is letters and digits (as the old panel took it).</summary>
    public static bool NameChar(char c) => char.IsLetterOrDigit(c);

    public static bool PortChar(char c) => c is >= '0' and <= '9';
}
