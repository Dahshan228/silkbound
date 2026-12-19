using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SilkboundLauncher.Bridge;
using SilkboundLauncher.Core;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]

namespace SilkboundLauncher;

/// <summary>
/// Silkbound Launcher on Linux: this process serves the launcher page and does its work; the page opens in the
/// player's browser, as an app window of its own when a Chromium browser is installed. Closing the page ends it.
/// One launcher at a time: starting it again opens the running one's page.
/// </summary>
internal static class Program
{
    private static string InstanceFile => Path.Combine(LauncherStateStore.AppDataDir, "linux-launcher.json");

    private static int Main(string[] args)
    {
        int? port = null;
        string? token = null;
        int? updatedFrom = null;
        var noBrowser = false;
        for (var i = 0; i < args.Length; i++)
        {
            var next = i + 1 < args.Length ? args[i + 1] : null;
            switch (args[i])
            {
                case "--port" when int.TryParse(next, out var p): port = p; i++; break;
                case "--token" when next != null: token = next; i++; break;
                case "--updated-from" when int.TryParse(next, out var pid): updatedFrom = pid; i++; break;
                case "--no-browser": noBrowser = true; break;
            }
        }

        // started by the launcher it replaced: that one closes first (it holds the port this one takes over)
        if (updatedFrom is { } oldPid)
        {
            try
            {
                using var old = Process.GetProcessById(oldPid);
                old.WaitForExit(15_000);
            }
            catch (ArgumentException)
            {
                // already gone
            }
        }
        if (Environment.ProcessPath is { } exe) LauncherSelfUpdate.CleanUp(exe);

        if (updatedFrom == null && OpenRunning()) return 0;

        token ??= Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var stop = new CancellationTokenSource();
        // a logout or Ctrl+C ends it as closing the page does (its instance file goes with it)
        using var onTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; stop.Cancel(); });
        using var onInt = PosixSignalRegistration.Create(PosixSignal.SIGINT, ctx => { ctx.Cancel = true; stop.Cancel(); });
        var loop = new LoopContext();
        var host = Listen(port ?? FreePort(), token, a => loop.Post(_ => a(), null), stop);
        WriteInstanceFile(host);
        loop.Post(_ => host.Bridge = new LauncherBridge(host), null);
        InstallDesktopEntry();

        Console.WriteLine($"Silkbound Launcher: {host.PageUrl}");
        if (updatedFrom == null && !noBrowser) OpenBrowser(host.PageUrl);
        _ = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested && !host.Idle()) await Task.Delay(2000);
            stop.Cancel();
        });

        loop.Run(stop.Token);
        host.Bridge?.Dispose();
        host.Stop();
        TryDelete(InstanceFile);   // an updated launcher, started after this one ends, writes its own
        return 0;
    }

    /// <summary>The port the replaced launcher held can take a moment to free up.</summary>
    private static LinuxLauncherHost Listen(int port, string token, Action<Action> onLoop, CancellationTokenSource stop)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return new LinuxLauncherHost(port, token, onLoop, stop);
            }
            catch (HttpListenerException) when (attempt < 20)
            {
                Thread.Sleep(250);
            }
        }
    }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint) probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private static void WriteInstanceFile(LinuxLauncherHost host)
    {
        Directory.CreateDirectory(LauncherStateStore.AppDataDir);
        File.WriteAllText(InstanceFile, JsonSerializer.Serialize(new { port = host.Port, token = host.Token }));
        File.SetUnixFileMode(InstanceFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    /// <summary>A launcher already running (its port answers): its page opens again, and this one ends.</summary>
    private static bool OpenRunning()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(InstanceFile));
            var port = doc.RootElement.GetProperty("port").GetInt32();
            var token = doc.RootElement.GetProperty("token").GetString();
            using var probe = new TcpClient();
            if (!probe.ConnectAsync(IPAddress.Loopback, port).Wait(1000)) return false;
            var url = $"http://127.0.0.1:{port}/index.html?t={token}";
            Console.WriteLine($"Silkbound Launcher (already running): {url}");
            OpenBrowser(url);
            return true;
        }
        catch
        {
            return false;   // none, or its file is left over from a crash
        }
    }

    /// <summary>
    /// An app window of its own (no tabs or address bar) in a Chromium browser when one is installed (a package or the
    /// Flatpak the Steam Deck offers); otherwise a tab of the default browser.
    /// </summary>
    internal static void OpenBrowser(string url)
    {
        foreach (var name in new[] { "google-chrome", "google-chrome-stable", "chromium", "chromium-browser", "brave-browser", "microsoft-edge", "vivaldi" })
        {
            if (FindOnPath(name) is { } browser)
            {
                Start(browser, $"--app={url}", "--window-size=1280,800", "--class=SilkboundLauncher");
                return;
            }
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var id in new[] { "com.google.Chrome", "org.chromium.Chromium", "com.brave.Browser", "com.microsoft.Edge" })
        {
            if (Directory.Exists(Path.Combine("/var/lib/flatpak/app", id)) ||
                Directory.Exists(Path.Combine(home, ".local", "share", "flatpak", "app", id)))
            {
                Start("flatpak", "run", id, $"--app={url}", "--window-size=1280,800");
                return;
            }
        }

        Start("xdg-open", url);
    }

    private static void Start(string file, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Couldn't open the browser ({ex.Message}): open the address above.");
        }
    }

    internal static string? FindOnPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir, name))
            .FirstOrDefault(File.Exists);

    /// <summary>
    /// The launcher in the desktop's app menu (and so in the Steam Deck's "Add to Steam"), pointing at this file
    /// wherever the player keeps it. Not for a build in the source tree.
    /// </summary>
    private static void InstallDesktopEntry()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe == null || LauncherSelfUpdate.IsDevBuild(exe)) return;

            var icon = Path.Combine(LauncherStateStore.AppDataDir, "silkbound-icon.png");
            if (!File.Exists(icon))
            {
                using var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("silkbound-icon.png");
                using var file = File.Create(icon);
                res?.CopyTo(file);
            }

            // the desktop entry's quoting: \ " ` $ escaped inside the quotes, % doubled
            var quoted = exe.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");
            var entry = string.Join("\n",
                "[Desktop Entry]",
                "Type=Application",
                "Name=Silkbound Launcher",
                "Comment=Co-op for Hollow Knight: Silksong",
                $"Exec=\"{quoted}\"",
                $"Icon={icon}",
                "Terminal=false",
                "Categories=Game;",
                "StartupWMClass=SilkboundLauncher",
                "");
            var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } xdg
                ? xdg
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
            var path = Path.Combine(dataHome, "applications", "silkbound-launcher.desktop");
            if (File.Exists(path) && File.ReadAllText(path) == entry) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, entry);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"No app menu entry ({ex.Message})");
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }

    /// <summary>
    /// The launcher's one thread, as WPF's dispatcher is on Windows: the bridge's messages and everything they await
    /// run here one at a time, so its state is never touched from two threads.
    /// </summary>
    private sealed class LoopContext : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

        public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException();

        public void Run(CancellationToken stop)
        {
            SetSynchronizationContext(this);
            try
            {
                foreach (var (callback, state) in _queue.GetConsumingEnumerable(stop))
                {
                    try { callback(state); }
                    catch (Exception ex) { Console.Error.WriteLine(ex); }
                }
            }
            catch (OperationCanceledException)
            {
                // the page closed, or an update took over
            }
        }
    }
}
