using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace SilkboundLauncher.Bridge;

/// <summary>The Windows window: WebView2 shows the page, WPF's dialogs pick files, NAudio plays the menu sounds.</summary>
internal sealed class WpfLauncherHost(MainWindow window, CoreWebView2 webView) : ILauncherHost, IDisposable
{
    public LauncherAudioPlayer Audio { get; } = new();

    public void PostToPage(string json) => window.Dispatcher.InvokeAsync(() => webView.PostWebMessageAsJson(json));

    public bool IsMaximized => window.WindowState == WindowState.Maximized;

    public void WindowControl(string action) => window.Dispatcher.InvokeAsync(() =>
    {
        switch (action)
        {
            case "drag":
                window.BeginDrag();
                break;
            case "minimize":
                window.WindowState = WindowState.Minimized;
                break;
            case "maximize":
                window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                break;
            case "close":
                window.Close();
                break;
        }
    });

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog(window) == true ? dialog.FolderName : null;
    }

    public string? PickZip(string title)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "Silkbound release zip (*.zip)|*.zip|All files (*.*)|*.*"
        };
        return dialog.ShowDialog(window) == true ? dialog.FileName : null;
    }

    public void LoadSfx(IReadOnlyDictionary<string, string> roleToWav) => Audio.LoadClips(roleToWav);

    public void PlaySfx(string role) => Audio.Play(role);

    public string RestartArguments => "";

    public void Shutdown() => Application.Current.Shutdown();

    public void Dispose() => Audio.Dispose();
}
