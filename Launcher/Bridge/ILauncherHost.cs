namespace SilkboundLauncher.Bridge;

/// <summary>
/// What the bridge needs from where the page runs: the Windows window (WebView2, WpfLauncherHost) or, on Linux, the
/// browser page the launcher serves (LinuxLauncherHost).
/// </summary>
internal interface ILauncherHost
{
    /// <summary>Sends one message (JSON) to the page; callable from any thread.</summary>
    void PostToPage(string json);

    bool IsMaximized { get; }

    /// <summary>The page's own title bar: drag, minimize, maximize, close.</summary>
    void WindowControl(string action);

    /// <summary>The chosen folder or .zip, or null when cancelled (or no picker is available).</summary>
    string? PickFolder(string title);

    string? PickZip(string title);

    /// <summary>The game's own menu sounds (role, extracted .wav), and one played.</summary>
    void LoadSfx(IReadOnlyDictionary<string, string> roleToWav);

    void PlaySfx(string role);

    /// <summary>Added to the updated launcher's arguments, so it takes over where this one stops.</summary>
    string RestartArguments { get; }

    void Shutdown();
}
