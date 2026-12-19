using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using SilkboundLauncher.Bridge;
using SilkboundLauncher.Core;

namespace SilkboundLauncher;

/// <summary>
/// The launcher page in the player's browser: served from 127.0.0.1 with the page's files, the game's menu sounds and
/// the bridge, a WebSocket the page reaches through bridge-browser.js as it reaches WebView2 on Windows. Only a page
/// this launcher opened talks to it: the WebSocket wants the token from the page's address, its own Origin and Host.
/// </summary>
internal sealed class LinuxLauncherHost : ILauncherHost
{
    private readonly HttpListener _listener = new();
    private readonly List<WebSocket> _pages = [];
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly Action<Action> _onLoop;
    private readonly CancellationTokenSource _stop;
    private IReadOnlyDictionary<string, string> _sfx = new Dictionary<string, string>();
    private readonly DateTime _started = DateTime.UtcNow;
    private DateTime? _lastPageGone;

    public int Port { get; }
    public string Token { get; }
    public string PageUrl => $"http://127.0.0.1:{Port}/index.html?t={Token}";
    public LauncherBridge? Bridge { get; set; }

    /// <param name="onLoop">Runs an action on the launcher's one thread, where the bridge lives (as WPF's dispatcher).</param>
    public LinuxLauncherHost(int port, string token, Action<Action> onLoop, CancellationTokenSource stop)
    {
        Port = port;
        Token = token;
        _onLoop = onLoop;
        _stop = stop;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
        _ = AcceptLoopAsync();
    }

    /// <summary>
    /// No page open for a while: 20 s after the last one closed (a reload or the updated launcher reconnects sooner),
    /// or 3 minutes after the start if none ever came (the browser didn't open; the address is printed to open by hand).
    /// </summary>
    public bool Idle()
    {
        lock (_pages)
        {
            if (_pages.Count > 0) return false;
            return _lastPageGone is { } gone
                ? DateTime.UtcNow - gone > TimeSpan.FromSeconds(20)
                : DateTime.UtcNow - _started > TimeSpan.FromMinutes(3);
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await _listener.GetContextAsync(); }
            catch (Exception) when (!_listener.IsListening) { return; }
            catch (HttpListenerException) { continue; }
            _ = Task.Run(() => ServeAsync(ctx));
        }
    }

    private async Task ServeAsync(HttpListenerContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;
        try
        {
            // another site's page (DNS rebinding) names its own host: only this launcher's address is served
            // (HttpListener already answers only 127.0.0.1, its prefix; this keeps that true whatever it does)
            if (req.Headers["Host"] != $"127.0.0.1:{Port}")
            {
                res.StatusCode = 403;
                return;
            }

            var path = req.Url?.AbsolutePath.TrimStart('/') ?? "";
            if (path == "bridge")
            {
                if (!req.IsWebSocketRequest || req.QueryString["t"] != Token ||
                    req.Headers["Origin"] != $"http://127.0.0.1:{Port}")
                {
                    res.StatusCode = 403;
                    return;
                }
                var ws = (await ctx.AcceptWebSocketAsync(null)).WebSocket;
                await PageLoopAsync(ws);
                return;
            }

            if (path.StartsWith("sfx/", StringComparison.Ordinal))
            {
                var role = Path.GetFileNameWithoutExtension(path);
                if (_sfx.TryGetValue(role, out var wav) && File.Exists(wav))
                {
                    res.ContentType = "audio/wav";
                    await using var file = File.OpenRead(wav);
                    await file.CopyToAsync(res.OutputStream);
                }
                else res.StatusCode = 404;
                return;
            }

            var (stream, contentType) = WebAssets.Open(path);
            if (stream == null)
            {
                res.StatusCode = 404;
                return;
            }
            res.ContentType = contentType;
            res.Headers["Cache-Control"] = "no-store";
            await using (stream) await stream.CopyToAsync(res.OutputStream);
        }
        catch
        {
            // the page went away mid-request
        }
        finally
        {
            try { res.Close(); } catch { }
        }
    }

    private async Task PageLoopAsync(WebSocket ws)
    {
        lock (_pages) _pages.Add(ws);
        var buffer = new byte[64 * 1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await ws.ReceiveAsync(buffer, _stop.Token);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    message.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                var json = Encoding.UTF8.GetString(message.ToArray());
                _onLoop(() => _ = Bridge?.HandleMessageAsync(json));
            }
        }
        catch
        {
            // closed by the browser
        }
        finally
        {
            lock (_pages)
            {
                _pages.Remove(ws);
                _lastPageGone = DateTime.UtcNow;
            }
            ws.Dispose();
        }
    }

    public void PostToPage(string json) => _ = SendAsync(json);

    private async Task SendAsync(string json)
    {
        WebSocket[] pages;
        lock (_pages) pages = _pages.ToArray();
        var bytes = Encoding.UTF8.GetBytes(json);
        await _sendGate.WaitAsync();   // a WebSocket takes one send at a time
        try
        {
            foreach (var page in pages)
            {
                try { await page.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
                catch { /* closing */ }
            }
        }
        finally
        {
            _sendGate.Release();
        }
    }

    // the browser's own window frame does these
    public bool IsMaximized => false;

    public void WindowControl(string action) { }

    public string? PickFolder(string title) => Pick(title, folder: true);

    public string? PickZip(string title) => Pick(title, folder: false);

    /// <summary>The desktop's own file dialog: KDE's (the Steam Deck's desktop) or GNOME's.</summary>
    private string? Pick(string title, bool folder)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var kde = (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase);
        var kdialog = Program.FindOnPath("kdialog");
        var zenity = Program.FindOnPath("zenity");
        string[]? args = null;
        string? tool = null;
        if (kdialog != null && (kde || zenity == null))
        {
            tool = kdialog;
            args = folder
                ? ["--title", title, "--getexistingdirectory", home]
                : ["--title", title, "--getopenfilename", home, "*.zip"];
        }
        else if (zenity != null)
        {
            tool = zenity;
            args = folder
                ? ["--file-selection", "--directory", $"--title={title}"]
                : ["--file-selection", $"--title={title}", "--file-filter=*.zip"];
        }

        if (tool == null)
        {
            PostToPage(JsonSerializer.Serialize(new
            {
                type = "toast",
                payload = new { level = "error", message = "No file dialog found (kdialog or zenity): install one, or put the .zip in Downloads." }
            }));
            return null;
        }

        var psi = new ProcessStartInfo(tool) { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var a in args!) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi);
        if (proc == null) return null;
        var chosen = proc.StandardOutput.ReadToEnd().Trim();
        proc.WaitForExit();
        return proc.ExitCode == 0 && chosen.Length > 0 ? chosen : null;
    }

    // the page plays them (bridge-browser.js), fetched from /sfx/<role>.wav
    public void LoadSfx(IReadOnlyDictionary<string, string> roleToWav) => _sfx = roleToWav;

    public void PlaySfx(string role) { }

    // the updated launcher listens where this one did, so the open page reconnects to it instead of a new one opening
    public string RestartArguments => $"--port {Port} --token {Token}";

    public void Shutdown() => _stop.Cancel();

    public void Stop()
    {
        try { _listener.Stop(); } catch { }
    }
}
