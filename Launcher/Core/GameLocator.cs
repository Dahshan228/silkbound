using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SilkboundLauncher.Core;

/// <summary>
/// Discovers Steam, Xbox Game Pass, and custom Hollow Knight: Silksong installations and classifies their mod state.
/// </summary>
internal static partial class GameLocator
{
    public const string SteamAppId = "1030300";
    public static readonly string SilksongExeName = OperatingSystem.IsWindows() ? "Hollow Knight Silksong.exe" : "Hollow Knight Silksong";

    /// <summary>
    /// Doorstop's loader for an isolated install, from the game folder. Windows: winhttp.dll beside the exe (Windows only
    /// loads it from there). Linux: libdoorstop.so inside Silkbound\, preloaded by its full path at launch, so nothing
    /// lands beside the game.
    /// </summary>
    public static readonly string LoaderRelativePath = OperatingSystem.IsWindows()
        ? "winhttp.dll"
        : Path.Combine("Silkbound", "libdoorstop.so");
    public const string SteamFolderName = "Hollow Knight Silksong";
    public const string GamePassPackageName = "TeamCherry.HollowKnightSilksong";
    public const string GamePassDefaultAppId = "Hollow.Knight.Silksong";

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex LibraryPathRegex();

    [GeneratedRegex("\"([^\"]+)\"\\s+\"([^\"]*)\"")]
    private static partial Regex AcfKeyValueRegex();

    public static IReadOnlyList<string> ParseSteamLibraryFolders(string vdfContent)
    {
        var paths = new List<string>();
        foreach (Match match in LibraryPathRegex().Matches(vdfContent))
        {
            var raw = match.Groups[1].Value.Replace(@"\\", @"\").Trim();
            if (!string.IsNullOrEmpty(raw) && !paths.Contains(raw, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(raw);
            }
        }
        return paths;
    }

    public static (string? InstallDir, string? BuildId) ParseAppManifest(string acfContent)
    {
        string? installDir = null;
        string? buildId = null;
        foreach (Match match in AcfKeyValueRegex().Matches(acfContent))
        {
            var key = match.Groups[1].Value;
            var val = match.Groups[2].Value;
            if (string.Equals(key, "installdir", StringComparison.OrdinalIgnoreCase)) installDir = val;
            else if (string.Equals(key, "buildid", StringComparison.OrdinalIgnoreCase)) buildId = val;
        }
        return (installDir, buildId);
    }

    public static string? ParseInstalledVersion(string? versionFileContent)
    {
        if (string.IsNullOrWhiteSpace(versionFileContent)) return null;
        var firstLine = versionFileContent
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim().TrimStart('\uFEFF');
        if (string.IsNullOrEmpty(firstLine)) return null;
        const string prefix = "SilksongCoop ";
        return firstLine.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? firstLine[prefix.Length..].Trim()
            : firstLine;
    }

    public static bool IsLocalTestBuildVersion(string? versionFileContent)
    {
        if (string.IsNullOrWhiteSpace(versionFileContent)) return false;
        var lines = versionFileContent.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        return lines.Length >= 2 && lines[1].TrimStart().StartsWith("Local build", StringComparison.OrdinalIgnoreCase);
    }

    public static DetectedGameInstall? InspectDirectory(
        string rootPath,
        GameEdition edition,
        string? id = null,
        string? displayName = null,
        string? buildId = null,
        string? packageFamilyName = null,
        string? packageAppId = null,
        bool? isRunningOverride = null)
    {
        if (string.IsNullOrWhiteSpace(rootPath)) return null;
        var normalizedRoot = Path.GetFullPath(rootPath.Trim().TrimEnd('\\', '/'));
        var exePath = Path.Combine(normalizedRoot, SilksongExeName);
        if (!File.Exists(exePath)) return null;

        var doorstopIniPath = Path.Combine(normalizedRoot, "doorstop_config.ini");
        var doorstopIni = File.Exists(doorstopIniPath) ? File.ReadAllText(doorstopIniPath) : null;
        var doorstopEnabled = DoorstopConfig.ReadEnabled(doorstopIni);
        var winhttpExists = File.Exists(Path.Combine(normalizedRoot, LoaderRelativePath));

        var isolatedRoot = Path.Combine(normalizedRoot, "Silkbound");
        var isolatedBepInEx = Path.Combine(isolatedRoot, "BepInEx");
        var isolatedBossRule = Path.Combine(isolatedBepInEx, "plugins", "BossRule", "BossRule.dll");
        var isolatedSsmp = Path.Combine(isolatedBepInEx, "plugins", "SSMP", "SSMP.dll");
        var isolatedVersionPath = Path.Combine(isolatedRoot, "VERSION.txt");
        var hasIsolated = winhttpExists && File.Exists(isolatedBossRule) && File.Exists(isolatedSsmp);

        var legacyBepInEx = Path.Combine(normalizedRoot, "BepInEx");
        var legacyBossRule = Path.Combine(legacyBepInEx, "plugins", "BossRule", "BossRule.dll");
        var legacySsmp = Path.Combine(legacyBepInEx, "plugins", "SSMP", "SSMP.dll");
        var legacyVersionPath = Path.Combine(normalizedRoot, "VERSION.txt");
        var hasLegacy = Directory.Exists(legacyBepInEx) && (File.Exists(legacyBossRule) || File.Exists(legacySsmp));

        var probeInIsolated = Directory.Exists(Path.Combine(isolatedBepInEx, "plugins", "CoopProbe"));
        var probeInLegacy = Directory.Exists(Path.Combine(legacyBepInEx, "plugins", "CoopProbe"));

        var isolatedVerContent = File.Exists(isolatedVersionPath) ? File.ReadAllText(isolatedVersionPath) : null;
        var legacyVerContent = File.Exists(legacyVersionPath) ? File.ReadAllText(legacyVersionPath) : null;
        var activeVerContent = hasIsolated ? isolatedVerContent : legacyVerContent;

        var isTestMode = probeInIsolated || probeInLegacy ||
                         IsLocalTestBuildVersion(isolatedVerContent) ||
                         IsLocalTestBuildVersion(legacyVerContent);

        var kind = isTestMode ? ModInstallKind.TestMode
            : hasIsolated ? ModInstallKind.Isolated
            : hasLegacy ? ModInstallKind.Legacy
            : ModInstallKind.Vanilla;

        var activeBepInEx = hasIsolated ? isolatedBepInEx : legacyBepInEx;
        var logPath = Path.Combine(activeBepInEx, "LogOutput.log");
        var marksPath = Path.Combine(activeBepInEx, "plugins", "BossRule", "marks");

        var running = isRunningOverride ?? IsGameRunningAt(normalizedRoot);

        return new DetectedGameInstall
        {
            Id = id ?? $"{edition.ToString().ToLowerInvariant()}:{normalizedRoot.ToLowerInvariant()}",
            Edition = edition,
            DisplayName = displayName ?? edition switch
            {
                GameEdition.Steam => "Steam",
                GameEdition.GamePass => "Xbox Game Pass",
                _ => "Custom Folder"
            },
            RootPath = normalizedRoot,
            ExecutablePath = exePath,
            BuildId = buildId,
            InstallKind = kind,
            InstalledVersion = ParseInstalledVersion(activeVerContent),
            IsTestMode = isTestMode,
            HasLegacyBepInEx = hasLegacy,
            DoorstopEnabledByDefault = doorstopEnabled,
            PackageFamilyName = packageFamilyName,
            PackageAppId = packageAppId,
            LogPath = File.Exists(logPath) ? logPath : Path.Combine(isolatedBepInEx, "LogOutput.log"),
            MarksPath = Directory.Exists(marksPath) ? marksPath : Path.Combine(isolatedBepInEx, "plugins", "BossRule", "marks"),
            IsRunning = running
        };
    }

    public static IReadOnlyList<DetectedGameInstall> DiscoverAll(LauncherState state)
    {
        var found = new List<DetectedGameInstall>();
        var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (root, buildId) in FindSteamCandidates())
        {
            var inspected = InspectDirectory(root, GameEdition.Steam, id: "steam", displayName: "Steam", buildId: buildId);
            if (inspected != null && seenRoots.Add(inspected.RootPath))
            {
                found.Add(inspected);
            }
        }

        foreach (var gp in OperatingSystem.IsWindows() ? FindGamePassCandidates() : [])
        {
            var inspected = InspectDirectory(
                gp.RootPath,
                GameEdition.GamePass,
                id: "gamepass",
                displayName: "Xbox Game Pass",
                buildId: gp.Version,
                packageFamilyName: gp.PackageFamilyName,
                packageAppId: GamePassDefaultAppId);
            if (inspected != null && seenRoots.Add(inspected.RootPath))
            {
                found.Add(inspected);
            }
        }

        if (!string.IsNullOrWhiteSpace(state.CustomGamePath))
        {
            var custom = InspectDirectory(state.CustomGamePath, GameEdition.Custom, id: "custom", displayName: "Custom Install");
            if (custom != null && seenRoots.Add(custom.RootPath))
            {
                found.Add(custom);
            }
        }

        return found;
    }

    public static bool IsGameRunningAt(string gameRoot)
    {
        if (!OperatingSystem.IsWindows()) return IsGameRunningAtLinux(gameRoot);
        try
        {
            var normalized = Path.GetFullPath(gameRoot).TrimEnd('\\', '/');
            foreach (var proc in Process.GetProcessesByName("Hollow Knight Silksong"))
            {
                try
                {
                    var path = proc.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(path) &&
                        path.StartsWith(normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch
                {
                    // Access denied on packaged/elevated process main module is ignored; fallback by edition path check below.
                }
            }
        }
        catch
        {
            // Ignore process enumeration errors.
        }
        return false;
    }

    /// <summary>
    /// Linux: a process's name is cut to 15 characters ("Hollow Knight S"), so the game is found by the file its
    /// process runs (/proc/&lt;pid&gt;/exe), which also tells copies in different folders apart.
    /// </summary>
    private static bool IsGameRunningAtLinux(string gameRoot)
    {
        var exe = Path.Combine(Path.GetFullPath(gameRoot), SilksongExeName);
        try
        {
            foreach (var proc in Directory.EnumerateDirectories("/proc"))
            {
                try
                {
                    if (new FileInfo(Path.Combine(proc, "exe")).LinkTarget == exe) return true;
                }
                catch
                {
                    // another user's process, or one that just ended
                }
            }
        }
        catch
        {
            // no /proc: treat as not running
        }
        return false;
    }

    /// <summary>
    /// Where Steam keeps its files on Linux: the native package (~/.local/share/Steam, also reached through ~/.steam),
    /// the Flatpak and the Snap. Links are followed, so one Steam found twice counts once.
    /// </summary>
    internal static IEnumerable<string> LinuxSteamRootCandidates(string home) =>
    [
        Path.Combine(home, ".local", "share", "Steam"),
        Path.Combine(home, ".steam", "steam"),
        Path.Combine(home, ".steam", "root"),
        Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
        Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam")
    ];

    private static IEnumerable<(string Root, string? BuildId)> FindSteamCandidates()
    {
        var steamRoots = new List<string>();
        foreach (var candidate in OperatingSystem.IsWindows()
            ? new[]
            {
                Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string,
                Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string,
                Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string,
                @"C:\Program Files (x86)\Steam"
            }
            : LinuxSteamRootCandidates(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
                .Select(p => Directory.Exists(p) ? new DirectoryInfo(p).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? p : null))
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var full = Path.GetFullPath(OperatingSystem.IsWindows() ? candidate.Replace('/', '\\') : candidate);
            if (Directory.Exists(full) && !steamRoots.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                steamRoots.Add(full);
            }
        }

        var libraryRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sr in steamRoots)
        {
            libraryRoots.Add(sr);
            var vdf = Path.Combine(sr, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                foreach (var lib in ParseSteamLibraryFolders(File.ReadAllText(vdf)))
                {
                    libraryRoots.Add(lib);
                }
            }
        }

        foreach (var lib in libraryRoots)
        {
            var steamApps = Path.Combine(lib, "steamapps");
            var acf = Path.Combine(steamApps, $"appmanifest_{SteamAppId}.acf");
            string? installDir = null;
            string? buildId = null;
            if (File.Exists(acf))
            {
                (installDir, buildId) = ParseAppManifest(File.ReadAllText(acf));
            }
            var dir = Path.Combine(steamApps, "common", string.IsNullOrWhiteSpace(installDir) ? SteamFolderName : installDir);
            if (Directory.Exists(dir))
            {
                yield return (dir, buildId);
            }
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static IEnumerable<(string RootPath, string? PackageFamilyName, string? Version)> FindGamePassCandidates()
    {
        var results = new List<(string RootPath, string? PackageFamilyName, string? Version)>();
        var pfn = FindGamePassPackageFamilyFromRegistry();
        string? regVersion = pfn.Version;

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            var content = Path.Combine(drive.RootDirectory.FullName, "XboxGames", "Hollow Knight- Silksong", "Content");
            if (Directory.Exists(content))
            {
                results.Add((content, pfn.PackageFamilyName ?? "TeamCherry.HollowKnightSilksong_y4jvztpgccj42", regVersion));
            }
        }

        if (results.Count == 0 && !string.IsNullOrEmpty(pfn.InstallLocation) && Directory.Exists(pfn.InstallLocation))
        {
            results.Add((pfn.InstallLocation, pfn.PackageFamilyName, regVersion));
        }

        return results;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static (string? PackageFamilyName, string? InstallLocation, string? Version) FindGamePassPackageFamilyFromRegistry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
            if (key == null) return (null, null, null);
            foreach (var subName in key.GetSubKeyNames())
            {
                if (!subName.StartsWith(GamePassPackageName + "_", StringComparison.OrdinalIgnoreCase)) continue;
                using var sub = key.OpenSubKey(subName);
                var pfn = sub?.GetValue("PackageFamilyName") as string;
                var root = sub?.GetValue("PackageRootFolder") as string;
                var parts = subName.Split('_');
                var ver = parts.Length >= 2 ? parts[1] : null;
                if (string.IsNullOrEmpty(pfn) && parts.Length >= 5)
                {
                    pfn = $"{parts[0]}_{parts[^1]}";
                }
                return (pfn, root, ver);
            }
        }
        catch
        {
            // Ignore registry lookup failures.
        }
        return (null, null, null);
    }
}
