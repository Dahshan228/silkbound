using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using SilkboundLauncher.Core;

namespace SilkboundLauncher.Bridge;

/// <summary>
/// Handles JSON RPC messages between the WebView2 Silksong UI and C# launcher services.
/// </summary>
internal sealed class LauncherBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly Window _window;
    private readonly CoreWebView2 _webView;
    private LauncherState _state;
    private IReadOnlyList<DetectedGameInstall> _installs = [];
    private IReadOnlyList<ReleaseInfo> _releases = [];
    private string? _lastUpdateError;
    private bool _authRequired;
    private bool _busy;
    private readonly CancellationTokenSource _monitorCts = new();
    private readonly LauncherAudioPlayer _audioPlayer = new();

    public IReadOnlyCollection<string> LoadedAudioRoles => _audioPlayer.LoadedRoles;

    public LauncherBridge(Window window, CoreWebView2 webView)
    {
        _window = window;
        _webView = webView;
        _state = LauncherStateStore.Load();
        var cached = GameAudioExtractor.GetCachedAudioFiles();
        if (cached.Count > 0) _audioPlayer.LoadClips(cached);
        _window.Closed += (_, _) =>
        {
            _monitorCts.Cancel();
            _audioPlayer.Dispose();
        };
        _ = MonitorRunningStateAsync(_monitorCts.Token);
    }

    public async Task HandleMessageAsync(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var type = root.GetProperty("type").GetString() ?? "";

            switch (type)
            {
                case "init":
                    RefreshState();
                    EmitSnapshot();
                    NotifyWindowStateChanged(_window.WindowState == WindowState.Maximized);
                    _ = EnsureGameAudioAsync();
                    _ = RefreshUpdatesAsync();
                    break;

                case "refreshInstalls":
                    RefreshState();
                    EmitSnapshot();
                    break;

                case "selectInstall":
                {
                    var id = root.GetProperty("id").GetString();
                    _state.SelectedInstallId = id;
                    LauncherStateStore.Save(_state);
                    RefreshState();
                    EmitSnapshot();
                    break;
                }

                case "browseGameFolder":
                    BrowseGameFolder();
                    break;

                case "launch":
                {
                    var modded = root.GetProperty("modded").GetBoolean();
                    await LaunchAsync(modded);
                    break;
                }

                case "checkUpdates":
                    await RefreshUpdatesAsync();
                    break;

                case "installRelease":
                {
                    var tag = root.GetProperty("tagName").GetString() ?? "";
                    var forceTest = root.TryGetProperty("allowOverwriteTestMode", out var f) && f.GetBoolean();
                    await InstallReleaseAsync(tag, forceTest);
                    break;
                }

                case "installLocalZip":
                {
                    var path = root.TryGetProperty("zipPath", out var zp) ? zp.GetString() : null;
                    var forceTest = root.TryGetProperty("allowOverwriteTestMode", out var f) && f.GetBoolean();
                    await InstallLocalZipAsync(path, forceTest);
                    break;
                }

                case "uninstall":
                    UninstallSelected();
                    break;

                case "saveProfile":
                {
                    var name = root.GetProperty("username").GetString() ?? "";
                    var dress = root.GetProperty("dressColor").GetInt32();
                    var explicitPath = root.TryGetProperty("settingsPath", out var sp) ? sp.GetString() : null;
                    SaveProfile(name, dress, explicitPath);
                    break;
                }

                case "saveSettings":
                    SaveLauncherSettings(root);
                    break;

                case "openPath":
                {
                    var kind = root.GetProperty("kind").GetString() ?? "game";
                    OpenPath(kind);
                    break;
                }

                case "openDonation":
                    OpenDonationPage();
                    break;

                case "backupSaves":
                    await BackupSavesAsync();
                    break;

                case "repairVanilla":
                    RepairVanillaConfig();
                    break;

                case "windowControl":
                {
                    var action = root.GetProperty("action").GetString() ?? "";
                    HandleWindowControl(action);
                    break;
                }

                case "playSfx":
                {
                    var role = root.TryGetProperty("role", out var rp) ? rp.GetString() ?? "" : "";
                    if (_state.SoundEnabled && !string.IsNullOrEmpty(role))
                    {
                        _audioPlayer.Play(role);
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            EmitToast("error", ex.Message);
        }
    }

    public void SetDragOverlay(bool visible) =>
        PostMessage("dragOverlay", new { visible });

    public async Task HandleDroppedZipAsync(string zipPath)
    {
        await _window.Dispatcher.InvokeAsync(() =>
        {
            PostMessage("droppedZip", new { zipPath, fileName = Path.GetFileName(zipPath) });
        });
    }

    private DetectedGameInstall? SelectedInstall() =>
        _installs.FirstOrDefault(i => string.Equals(i.Id, _state.SelectedInstallId, StringComparison.OrdinalIgnoreCase))
        ?? _installs.FirstOrDefault();

    private void RefreshState()
    {
        _installs = GameLocator.DiscoverAll(_state);
        if (_installs.Count > 0 && SelectedInstall() == null)
        {
            _state.SelectedInstallId = _installs[0].Id;
            LauncherStateStore.Save(_state);
        }
    }

    private void EmitSnapshot()
    {
        var selected = SelectedInstall();
        var edition = selected?.Edition ?? GameEdition.Steam;
        var profile = ProfileSettingsService.Load(edition);
        var localZips = GitHubReleaseService.FindLocalReleaseZips()
            .Select(p => new { path = p, name = Path.GetFileName(p) })
            .ToList();

        var launcherVersion = Assembly.GetExecutingAssembly()
            .GetName().Version?.ToString(3) ?? "0.3.29";

        var latestRelease = _releases.FirstOrDefault();
        var updateAvailable = selected != null &&
                              selected.InstallKind is ModInstallKind.Isolated or ModInstallKind.Legacy &&
                              latestRelease != null &&
                              GitHubReleaseService.CompareVersions(latestRelease.Version, selected.InstalledVersion) > 0;

        PostMessage("snapshot", new
        {
            launcherVersion,
            installs = _installs,
            selectedInstallId = selected?.Id,
            profile,
            dressColors = ProfileSettingsService.DressColors,
            releases = _releases,
            latestRelease,
            updateAvailable,
            updateError = _lastUpdateError,
            authRequired = _authRequired,
            localZips,
            patchNotes = PatchNotesCatalog.MergeWithGitHubReleases(_releases),
            latestBackup = SaveBackupService.GetLatestBackup(),
            settings = new
            {
                _state.GitHubRepo,
                hasToken = !string.IsNullOrEmpty(_state.ProtectedGitHubToken),
                _state.SoundEnabled,
                _state.EmbersEnabled
            }
        });
    }

    private async Task EnsureGameAudioAsync()
    {
        try
        {
            var roots = _installs.Select(i => i.RootPath).ToList();
            if (roots.Count == 0) return;
            var cached = await Task.Run(() => GameAudioExtractor.EnsureExtracted(roots));
            if (cached.Count > 0)
            {
                _audioPlayer.LoadClips(cached);
            }
        }
        catch
        {
            // No synthetic fallback tones; remain silent if game audio cannot be read.
        }
    }

    private async Task RefreshUpdatesAsync()
    {
        PostProgress("checking", "Checking GitHub releases...", null);
        var token = DpapiSecretStore.Unprotect(_state.ProtectedGitHubToken);
        var (releases, err, authReq) = await GitHubReleaseService.FetchReleasesAsync(_state.GitHubRepo, token);
        _releases = releases;
        _lastUpdateError = err;
        _authRequired = authReq;
        PostProgress("idle", "", null);
        EmitSnapshot();
        await UpdateLauncherAsync();
    }

    /// <summary>
    /// Swaps in the newest release's launcher when it differs from this one, then starts it and closes. Skipped while
    /// something else runs (an install is never cut off: the next start updates) and for a launcher built from source.
    /// </summary>
    private async Task UpdateLauncherAsync()
    {
        var exe = Environment.ProcessPath;
        if (_busy || exe == null || LauncherSelfUpdate.IsDevBuild(exe)) return;
        var asset = LauncherSelfUpdate.Pick(_releases, await Task.Run(() => LauncherSelfUpdate.Sha256Of(exe)));
        if (asset == null || _busy) return;

        _busy = true;
        try
        {
            var token = DpapiSecretStore.Unprotect(_state.ProtectedGitHubToken);
            var progress = new Progress<ProgressReport>(p => PostProgress(p.Stage, "Updating the launcher...", p.Percent));
            var downloaded = await GitHubReleaseService.DownloadAssetAsync(asset, token, progress);
            await Task.Run(() => LauncherSelfUpdate.Install(downloaded, asset, exe));
            Process.Start(new ProcessStartInfo(exe, $"--updated-from {Environment.ProcessId}")
            {
                WorkingDirectory = Path.GetDirectoryName(exe)!
            });
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            _busy = false;
            PostProgress("idle", "", null);
            EmitToast("error", $"Couldn't update the launcher: {ex.Message}");
        }
    }

    private void BrowseGameFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Hollow Knight: Silksong folder"
        };
        if (dialog.ShowDialog(_window) != true) return;

        var inspected = GameLocator.InspectDirectory(dialog.FolderName, GameEdition.Custom);
        if (inspected == null)
        {
            EmitToast("error", $"\"{dialog.FolderName}\" does not contain {GameLocator.SilksongExeName}.");
            return;
        }

        _state.CustomGamePath = inspected.RootPath;
        _state.SelectedInstallId = "custom";
        LauncherStateStore.Save(_state);
        RefreshState();
        EmitSnapshot();
        _ = EnsureGameAudioAsync();
        EmitToast("ok", $"Selected game folder: {inspected.RootPath}");
    }

    private async Task LaunchAsync(bool modded)
    {
        if (_busy) return;
        var install = SelectedInstall();
        if (install == null)
        {
            EmitToast("error", "No Hollow Knight: Silksong installation found. Choose Browse Folder in Settings.");
            return;
        }

        _busy = true;
        try
        {
            PostProgress("launching", modded ? "Awakening Silkbound..." : "Starting vanilla Silksong...", null);
            var msg = await GameLauncher.LaunchAsync(install, modded);
            RefreshState();
            EmitSnapshot();
            EmitToast("ok", msg);
        }
        catch (Exception ex)
        {
            EmitToast("error", ex.Message);
        }
        finally
        {
            _busy = false;
            PostProgress("idle", "", null);
        }
    }

    private async Task InstallReleaseAsync(string tagName, bool allowOverwriteTestMode)
    {
        if (_busy) return;
        var install = SelectedInstall();
        if (install == null)
        {
            EmitToast("error", "Select or browse to a Silksong install first.");
            return;
        }

        var release = _releases.FirstOrDefault(r => string.Equals(r.TagName, tagName, StringComparison.OrdinalIgnoreCase))
                      ?? _releases.FirstOrDefault();
        if (release == null)
        {
            EmitToast("error", "No downloadable release found. Try installing from a local .zip.");
            return;
        }

        _busy = true;
        try
        {
            var token = DpapiSecretStore.Unprotect(_state.ProtectedGitHubToken);
            var progress = new Progress<ProgressReport>(p => PostProgress(p.Stage, p.Message, p.Percent));
            var zipPath = await GitHubReleaseService.DownloadAssetAsync(release.ZipAsset, token, progress);
            await Task.Run(() => ArchiveInstaller.InstallFromZip(zipPath, install.RootPath, allowOverwriteTestMode, progress));

            RefreshState();
            EmitSnapshot();
            EmitToast("ok", $"Installed Silkbound {release.Version}. Steam launches remain vanilla.");
        }
        catch (Exception ex)
        {
            EmitToast("error", ex.Message);
        }
        finally
        {
            _busy = false;
            PostProgress("idle", "", null);
        }
    }

    private async Task InstallLocalZipAsync(string? zipPath, bool allowOverwriteTestMode)
    {
        if (_busy) return;
        var install = SelectedInstall();
        if (install == null)
        {
            EmitToast("error", "Select or browse to a Silksong install first.");
            return;
        }

        if (string.IsNullOrWhiteSpace(zipPath))
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Silkbound Release Archive (.zip)",
                Filter = "Silkbound release zip (*.zip)|*.zip|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog(_window) != true) return;
            zipPath = dlg.FileName;
        }

        _busy = true;
        try
        {
            var progress = new Progress<ProgressReport>(p => PostProgress(p.Stage, p.Message, p.Percent));
            await Task.Run(() => ArchiveInstaller.InstallFromZip(zipPath, install.RootPath, allowOverwriteTestMode, progress));

            _state.RecentLocalZipPath = zipPath;
            LauncherStateStore.Save(_state);
            RefreshState();
            EmitSnapshot();
            EmitToast("ok", $"Installed from {Path.GetFileName(zipPath)}. Steam launches remain vanilla.");
        }
        catch (Exception ex)
        {
            EmitToast("error", ex.Message);
        }
        finally
        {
            _busy = false;
            PostProgress("idle", "", null);
        }
    }

    private void UninstallSelected()
    {
        var install = SelectedInstall();
        if (install == null) return;
        if (install.IsTestMode)
        {
            EmitToast("error", "Uninstall blocked on Test-mode copy with CoopProbe.");
            return;
        }

        ArchiveInstaller.Uninstall(install.RootPath);
        RefreshState();
        EmitSnapshot();
        EmitToast("ok", $"Removed Silkbound from {install.DisplayName}.");
    }

    private void SaveProfile(string username, int dressColor, string? explicitPath)
    {
        var install = SelectedInstall();
        var edition = install?.Edition ?? GameEdition.Steam;
        var targetPath = explicitPath ?? ProfileSettingsService.PickPreferredSettingsPath(edition);
        if (string.IsNullOrEmpty(targetPath))
        {
            var baseDir = ProfileSettingsService.GetSilksongSaveBaseDir();
            targetPath = Path.Combine(baseDir, "default", "ssmp", "modsettings.json");
        }

        ProfileSettingsService.Save(targetPath, username, dressColor);
        EmitSnapshot();
        EmitToast("ok", "Saved co-op profile.");
    }

    private void SaveLauncherSettings(JsonElement root)
    {
        if (root.TryGetProperty("soundEnabled", out var se)) _state.SoundEnabled = se.GetBoolean();
        if (root.TryGetProperty("embersEnabled", out var ee)) _state.EmbersEnabled = ee.GetBoolean();
        if (root.TryGetProperty("gitHubRepo", out var repo) && !string.IsNullOrWhiteSpace(repo.GetString()))
        {
            _state.GitHubRepo = repo.GetString()!.Trim();
        }
        if (root.TryGetProperty("clearToken", out var ct) && ct.GetBoolean())
        {
            _state.ProtectedGitHubToken = null;
        }
        else if (root.TryGetProperty("gitHubToken", out var tok) && !string.IsNullOrWhiteSpace(tok.GetString()))
        {
            _state.ProtectedGitHubToken = DpapiSecretStore.Protect(tok.GetString());
        }

        LauncherStateStore.Save(_state);
        EmitSnapshot();
        EmitToast("ok", "Settings saved.");
        if (root.TryGetProperty("refreshReleases", out var rr) && rr.GetBoolean())
        {
            _ = RefreshUpdatesAsync();
        }
    }

    private async Task BackupSavesAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            PostProgress("backup", "Backing up Silksong saves...", null);
            var res = await Task.Run(() => SaveBackupService.CreateBackup());
            EmitSnapshot();
            EmitToast("ok", $"Backed up {res.FileCount} save files ({(res.SizeBytes / 1024.0):0} KB) to Documents\\Silkbound Backups.");
        }
        catch (Exception ex)
        {
            EmitToast("error", ex.Message);
        }
        finally
        {
            _busy = false;
            PostProgress("idle", "", null);
        }
    }

    private void RepairVanillaConfig()
    {
        var install = SelectedInstall();
        if (install == null)
        {
            EmitToast("error", "No game install selected.");
            return;
        }
        ArchiveInstaller.RepairVanillaConfig(install.RootPath);
        RefreshState();
        EmitSnapshot();
        EmitToast("ok", $"Verified {install.DisplayName}: Steam/Xbox launches stay vanilla.");
    }

    private async Task MonitorRunningStateAsync(CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2.5));
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (_installs.Count == 0) continue;
                var changed = false;
                foreach (var inst in _installs)
                {
                    if (GameLocator.IsGameRunningAt(inst.RootPath) != inst.IsRunning)
                    {
                        changed = true;
                        break;
                    }
                }
                if (changed)
                {
                    RefreshState();
                    EmitSnapshot();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Window closed cleanly.
        }
    }

    private void OpenDonationPage()
    {
        const string donationUrl = "https://ko-fi.com/dahshan228";
        Process.Start(new ProcessStartInfo(donationUrl) { UseShellExecute = true });
    }

    private void OpenPath(string kind)
    {
        if (kind == "backups")
        {
            Directory.CreateDirectory(SaveBackupService.DefaultBackupDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{SaveBackupService.DefaultBackupDir}\"") { UseShellExecute = true });
            return;
        }

        var install = SelectedInstall();
        if (install == null)
        {
            EmitToast("error", "No game install selected.");
            return;
        }

        var target = kind switch
        {
            "log" => File.Exists(install.LogPath) ? install.LogPath! : Path.GetDirectoryName(install.LogPath)!,
            "marks" => install.MarksPath!,
            _ => install.RootPath
        };

        if (File.Exists(target))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{target}\"") { UseShellExecute = true });
        }
        else if (Directory.Exists(target))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
        }
        else
        {
            EmitToast("info", $"Not created yet: {target}");
        }
    }

    public void NotifyWindowStateChanged(bool maximized) =>
        PostMessage("windowState", new { maximized });

    private void HandleWindowControl(string action)
    {
        _window.Dispatcher.InvokeAsync(() =>
        {
            switch (action)
            {
                case "drag":
                    if (_window is MainWindow mw)
                    {
                        mw.BeginDrag();
                    }
                    else
                    {
                        try { _window.DragMove(); } catch { }
                    }
                    break;
                case "minimize":
                    _window.WindowState = WindowState.Minimized;
                    break;
                case "maximize":
                    _window.WindowState = _window.WindowState == WindowState.Maximized
                        ? WindowState.Normal
                        : WindowState.Maximized;
                    break;
                case "close":
                    _window.Close();
                    break;
            }
        });
    }

    private void PostProgress(string stage, string message, double? percent) =>
        PostMessage("progress", new { stage, message, percent });

    private void EmitToast(string level, string message) =>
        PostMessage("toast", new { level, message });

    private void PostMessage(string type, object payload)
    {
        var wrapped = JsonSerializer.Serialize(new { type, payload }, JsonOptions);
        _window.Dispatcher.InvokeAsync(() => _webView.PostWebMessageAsJson(wrapped));
    }
}
