using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using SilkboundLauncher.Bridge;
using SilkboundLauncher.Core;

namespace SilkboundLauncher;

public partial class MainWindow : Window
{
    private const string VirtualHostOrigin = "https://silkbound.local/";
    private LauncherBridge? _bridge;

    public MainWindow()
    {
        InitializeComponent();
        WebView.DefaultBackgroundColor = Color.FromArgb(255, 5, 4, 4);
        WebView.AllowExternalDrop = false;
        if (!string.IsNullOrEmpty(App.VerifyRenderOutputPath))
        {
            ShowActivated = false;
            ShowInTaskbar = false;
        }
        Loaded += OnLoaded;
        DragEnter += OnDragEnter;
        DragOver += OnDragOver;
        DragLeave += OnDragLeave;
        Drop += OnFileDrop;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var userDataFolder = Path.Combine(
                LauncherStateStore.AppDataDir,
                string.IsNullOrEmpty(App.VerifyRenderOutputPath) ? "webview2" : "webview2-verify");
            Directory.CreateDirectory(userDataFolder);
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            await WebView.EnsureCoreWebView2Async(env);

            var core = WebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            core.AddWebResourceRequestedFilter(VirtualHostOrigin + "*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;

            _bridge = new LauncherBridge(this, core);
            core.WebMessageReceived += (_, args) => _ = _bridge.HandleMessageAsync(args.WebMessageAsJson);

            if (!string.IsNullOrEmpty(App.VerifyRenderOutputPath))
            {
                var logPath = App.VerifyRenderOutputPath + ".log";
                File.WriteAllText(logPath, "WebView2 initialized\n");
                core.NavigationCompleted += async (_, navArgs) =>
                {
                    File.AppendAllText(logPath, $"NavigationCompleted: IsSuccess={navArgs.IsSuccess}, Status={navArgs.WebErrorStatus}\n");
                    if (!navArgs.IsSuccess)
                    {
                        Close();
                        return;
                    }
                    await Task.Delay(900);
                    var outPath = App.VerifyRenderOutputPath!;
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
                    await using (var fs = File.Create(outPath))
                    {
                        await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
                    }
                    var subPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath))!, "launcher-versions.png");
                    await core.ExecuteScriptAsync("document.querySelector('[data-tab=\"versions\"]')?.click()");
                    await Task.Delay(350);
                    await using (var fs2 = File.Create(subPath))
                    {
                        await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs2);
                    }
                    var coopPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath))!, "launcher-coop.png");
                    await core.ExecuteScriptAsync("document.querySelector('[data-tab=\"coop\"]')?.click()");
                    await Task.Delay(350);
                    await using (var fs3 = File.Create(coopPath))
                    {
                        await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs3);
                    }
                    var settingsPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath))!, "launcher-settings.png");
                    await core.ExecuteScriptAsync("document.querySelector('[data-tab=\"settings\"]')?.click()");
                    await Task.Delay(350);
                    await using (var fs4 = File.Create(settingsPath))
                    {
                        await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs4);
                    }
                    var audioRoles = string.Join(",", _bridge?.LoadedAudioRoles.OrderBy(r => r) ?? Enumerable.Empty<string>());
                    File.AppendAllText(logPath, $"AudioLoaded: [{audioRoles}]\nCaptured previews to {outPath}, {subPath}, {coopPath}, {settingsPath}\n");
                    Close();
                };
            }

            core.Navigate(VirtualHostOrigin + "index.html");
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrEmpty(App.VerifyRenderOutputPath))
            {
                File.AppendAllText(App.VerifyRenderOutputPath + ".log", $"Exception: {ex}\n");
                Close();
                return;
            }
            MessageBox.Show(
                $"Failed to initialize WebView2 runtime:\n{ex.Message}",
                "Silkbound Launcher",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var uri = e.Request.Uri;
        if (!uri.StartsWith(VirtualHostOrigin, StringComparison.OrdinalIgnoreCase)) return;

        var rel = uri[VirtualHostOrigin.Length..].Split('?', '#')[0];
        if (string.IsNullOrWhiteSpace(rel)) rel = "index.html";

        var resPath = "SilkboundLauncher.wwwroot." + rel.Replace('/', '.').Replace('-', '_');
        var asm = Assembly.GetExecutingAssembly();
        var stream = asm.GetManifestResourceStream(resPath);

        if (stream == null)
        {
            // Fallback match when embedded resource names preserve hyphens in filenames.
            var exactSuffix = ".wwwroot." + rel.Replace('/', '.');
            var matched = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.Equals("SilkboundLauncher" + exactSuffix, StringComparison.OrdinalIgnoreCase));
            if (matched != null)
            {
                stream = asm.GetManifestResourceStream(matched);
            }
        }

        if (stream == null)
        {
            e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
            return;
        }

        var contentType = Path.GetExtension(rel).ToLowerInvariant() switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".ttf" => "font/ttf",
            ".woff2" => "font/woff2",
            ".ogg" => "audio/ogg",
            ".wav" => "audio/wav",
            ".txt" => "text/plain; charset=utf-8",
            _ => "application/octet-stream"
        };

        e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(
            stream,
            200,
            "OK",
            $"Content-Type: {contentType}\r\nCache-Control: no-store, no-cache, must-revalidate");
    }

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        if (HasZipDrop(e))
        {
            e.Effects = DragDropEffects.Copy;
            _bridge?.SetDragOverlay(true);
            e.Handled = true;
            return;
        }
        e.Effects = DragDropEffects.None;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (HasZipDrop(e))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }
        e.Effects = DragDropEffects.None;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        _bridge?.SetDragOverlay(false);
    }

    private void OnFileDrop(object sender, DragEventArgs e)
    {
        _bridge?.SetDragOverlay(false);
        if (_bridge == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
        var zip = files?.FirstOrDefault(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(zip))
        {
            _ = _bridge.HandleDroppedZipAsync(zip);
        }
    }

    private static bool HasZipDrop(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return false;
        var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
        return files?.Any(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) == true;
    }
}
