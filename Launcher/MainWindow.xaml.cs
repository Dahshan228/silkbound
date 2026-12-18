using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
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
        StateChanged += (_, _) => _bridge?.NotifyWindowStateChanged(WindowState == WindowState.Maximized);
        DragEnter += OnDragEnter;
        DragOver += OnDragOver;
        DragLeave += OnDragLeave;
        Drop += OnFileDrop;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);

        // Keep WindowStyle="None" in XAML so creation never flashes a white caption bar, then add
        // WS_CAPTION + frame styles so Windows Snap, maximize work-area sizing, and Aero shadows work.
        var style = GetWindowLong(hwnd, GWL_STYLE);
        style |= WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU;
        SetWindowLong(hwnd, GWL_STYLE, style);

        base.OnSourceInitialized(e);

        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    internal void BeginDrag()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || (GetAsyncKeyState(VK_LBUTTON) & 0x8000) == 0) return;

        GetCursorPos(out var pt);

        if (WindowState == WindowState.Maximized)
        {
            var work = GetMonitorWorkArea(hwnd, applyAutoHideInset: false);
            var ratioX = Math.Clamp((pt.X - work.Left) / (double)Math.Max(1, work.Right - work.Left), 0.0, 1.0);
            var restoreWidth = RestoreBounds.Width > 0 ? RestoreBounds.Width : Width;

            var source = PresentationSource.FromVisual(this);
            var cursorDip = source?.CompositionTarget != null
                ? source.CompositionTarget.TransformFromDevice.Transform(new System.Windows.Point(pt.X, pt.Y))
                : new System.Windows.Point(pt.X, pt.Y);

            WindowState = WindowState.Normal;
            Left = cursorDip.X - restoreWidth * ratioX;
            Top = cursorDip.Y - 18;
        }

        ReleaseCapture();
        var lParam = (IntPtr)unchecked((int)(((uint)(ushort)pt.Y << 16) | (ushort)pt.X));
        SendMessage(hwnd, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, lParam);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_NCCALCSIZE && wParam != IntPtr.Zero)
        {
            var nc = Marshal.PtrToStructure<NCCALCSIZE_PARAMS>(lParam);
            if (IsZoomed(hwnd))
            {
                nc.rgrc0 = GetMonitorWorkArea(hwnd, applyAutoHideInset: true);
            }
            else if (TryIsWindowArranged(hwnd))
            {
                // Snapped windows also overhang the screen by the invisible frame border unless clamped.
                var work = GetMonitorWorkArea(hwnd, applyAutoHideInset: false);
                if (work.Right > work.Left && work.Bottom > work.Top)
                {
                    nc.rgrc0.Left = Math.Max(nc.rgrc0.Left, work.Left);
                    nc.rgrc0.Top = Math.Max(nc.rgrc0.Top, work.Top);
                    nc.rgrc0.Right = Math.Min(nc.rgrc0.Right, work.Right);
                    nc.rgrc0.Bottom = Math.Min(nc.rgrc0.Bottom, work.Bottom);
                }
            }
            Marshal.StructureToPtr(nc, lParam, false);
            handled = true;
            return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    private static RECT GetMonitorWorkArea(IntPtr hwnd, bool applyAutoHideInset)
    {
        var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero) return default;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info)) return default;

        var work = info.rcWork;
        if (!applyAutoHideInset) return work;

        // Leave 2px along an auto-hidden taskbar edge so Windows still raises the taskbar on hover.
        if (work.Left == info.rcMonitor.Left &&
            work.Top == info.rcMonitor.Top &&
            work.Right == info.rcMonitor.Right &&
            work.Bottom == info.rcMonitor.Bottom)
        {
            var stateData = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
            if ((SHAppBarMessage(ABM_GETSTATE, ref stateData).ToInt64() & ABS_AUTOHIDE) != 0)
            {
                const int inset = 2;
                if (HasAutoHideBar(info.rcMonitor, ABE_LEFT)) work.Left += inset;
                if (HasAutoHideBar(info.rcMonitor, ABE_TOP)) work.Top += inset;
                if (HasAutoHideBar(info.rcMonitor, ABE_RIGHT)) work.Right -= inset;
                if (HasAutoHideBar(info.rcMonitor, ABE_BOTTOM)) work.Bottom -= inset;
            }
        }

        return work;
    }

    private static bool HasAutoHideBar(RECT monitorRect, uint edge)
    {
        var abd = new APPBARDATA
        {
            cbSize = Marshal.SizeOf<APPBARDATA>(),
            uEdge = edge,
            rc = monitorRect
        };
        return SHAppBarMessage(ABM_GETAUTOHIDEBAREX, ref abd) != IntPtr.Zero;
    }

    private static bool TryIsWindowArranged(IntPtr hwnd)
    {
        try
        {
            return IsWindowArranged(hwnd);
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    private const int GWL_STYLE = -16;
    private const int WS_CAPTION = 0x00C00000;
    private const int WS_SYSMENU = 0x00080000;
    private const int WS_THICKFRAME = 0x00040000;
    private const int WS_MINIMIZEBOX = 0x00020000;
    private const int WS_MAXIMIZEBOX = 0x00010000;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;

    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 2;
    private const int VK_LBUTTON = 0x01;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private const uint ABM_GETSTATE = 4;
    private const uint ABM_GETAUTOHIDEBAREX = 11;
    private const int ABS_AUTOHIDE = 1;
    private const uint ABE_LEFT = 0;
    private const uint ABE_TOP = 1;
    private const uint ABE_RIGHT = 2;
    private const uint ABE_BOTTOM = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NCCALCSIZE_PARAMS
    {
        public RECT rgrc0;
        public RECT rgrc1;
        public RECT rgrc2;
        public IntPtr lppos;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowArranged(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll")]
    private static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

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
