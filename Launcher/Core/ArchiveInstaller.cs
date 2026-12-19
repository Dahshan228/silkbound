using System.IO;
using System.IO.Compression;

namespace SilkboundLauncher.Core;

/// <summary>
/// Installs, updates, migrates, and cleanly removes Silkbound inside <c>&lt;GameDir&gt;\Silkbound\</c>
/// while keeping <c>doorstop_config.ini</c> disabled by default so Steam/Xbox launches remain vanilla.
/// </summary>
internal static class ArchiveInstaller
{
    // the zip's loader for this system: a release from before 0.3.43 has no libdoorstop.so, so Linux refuses it
    private static readonly string[] RequiredRelativeFiles =
    [
        OperatingSystem.IsWindows() ? "winhttp.dll" : "libdoorstop.so",
        "BepInEx/core/BepInEx.Preloader.dll",
        "BepInEx/plugins/SSMP/SSMP.dll",
        "BepInEx/plugins/BossRule/BossRule.dll"
    ];

    public static string? DetectArchivePrefix(IEnumerable<string> entryNames)
    {
        var normalized = entryNames
            .Select(e => e.Replace('\\', '/').TrimStart('/'))
            .Where(e => !string.IsNullOrWhiteSpace(e) && !e.EndsWith('/'))
            .ToList();

        if (HasAllRequired(normalized, "")) return "";

        var topDirs = normalized
            .Select(e => e.IndexOf('/') is int idx && idx > 0 ? e[..idx] : null)
            .Where(d => d != null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (topDirs.Count == 1)
        {
            var prefix = topDirs[0]! + "/";
            if (HasAllRequired(normalized, prefix)) return prefix;
        }

        return null;
    }

    private static bool HasAllRequired(IReadOnlyCollection<string> normalizedEntries, string prefix) =>
        RequiredRelativeFiles.All(req =>
            normalizedEntries.Contains(prefix + req, StringComparer.OrdinalIgnoreCase));

    public static void InstallFromZip(
        string zipPath,
        string gameDir,
        bool allowOverwriteTestMode = false,
        IProgress<ProgressReport>? progress = null)
    {
        if (!File.Exists(zipPath)) throw new FileNotFoundException("Release archive not found.", zipPath);
        var fullGameDir = Path.GetFullPath(gameDir);
        if (!File.Exists(Path.Combine(fullGameDir, GameLocator.SilksongExeName)))
        {
            throw new InvalidOperationException($"\"{fullGameDir}\" does not contain {GameLocator.SilksongExeName}.");
        }

        var current = GameLocator.InspectDirectory(fullGameDir, GameEdition.Custom);
        if (current is { IsRunning: true })
        {
            throw new InvalidOperationException("Close Hollow Knight: Silksong before installing or updating Silkbound.");
        }
        if (current is { IsTestMode: true } && !allowOverwriteTestMode)
        {
            throw new InvalidOperationException(
                "This install is currently in Test mode (CoopProbe / Local build). Confirm overwriting Test mode or switch to Play mode first.");
        }

        progress?.Report(new ProgressReport("extracting", "Inspecting release archive...", 10));
        var staging = Path.Combine(Path.GetTempPath(), "SilkboundStaging_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            string? prefix;
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                prefix = DetectArchivePrefix(archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).Select(e => e.FullName));
                if (prefix == null)
                {
                    if (!OperatingSystem.IsWindows() &&
                        archive.Entries.Any(e => e.Name.Equals("winhttp.dll", StringComparison.OrdinalIgnoreCase)))
                    {
                        throw new InvalidOperationException(
                            "This Silkbound release is from before Linux support: install 0.3.43 or newer.");
                    }
                    throw new InvalidOperationException(
                        "Invalid Silkbound archive: missing required Doorstop, BepInEx, SSMP, or BossRule files.");
                }

                var fileEntries = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
                for (var i = 0; i < fileEntries.Count; i++)
                {
                    var entry = fileEntries[i];
                    var rel = entry.FullName.Replace('\\', '/').TrimStart('/');
                    if (!string.IsNullOrEmpty(prefix))
                    {
                        if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                        rel = rel[prefix.Length..];
                    }
                    var dest = Path.GetFullPath(Path.Combine(staging, rel.Replace('/', Path.DirectorySeparatorChar)));
                    if (!dest.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Unsafe archive path: {entry.FullName}");
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    entry.ExtractToFile(dest, overwrite: true);

                    if (i % 5 == 0 || i == fileEntries.Count - 1)
                    {
                        var pct = 10.0 + 55.0 * (i + 1) / Math.Max(1, fileEntries.Count);
                        progress?.Report(new ProgressReport("extracting", "Extracting mod files...", pct));
                    }
                }
            }

            progress?.Report(new ProgressReport("installing", "Configuring isolated Silkbound runtime...", 75));
            var isolatedRoot = Path.Combine(fullGameDir, "Silkbound");
            var preservedBackup = Path.Combine(staging, "_preserved");
            PreserveUserFiles(fullGameDir, isolatedRoot, preservedBackup);

            if (Directory.Exists(isolatedRoot))
            {
                Directory.Delete(isolatedRoot, recursive: true);
            }
            Directory.CreateDirectory(isolatedRoot);

            if (OperatingSystem.IsWindows())
            {
                CopyFileIfExists(Path.Combine(staging, "winhttp.dll"), Path.Combine(fullGameDir, "winhttp.dll"));
                CopyFileIfExists(Path.Combine(staging, ".doorstop_version"), Path.Combine(fullGameDir, ".doorstop_version"));

                var stagedDoorstop = Path.Combine(staging, "doorstop_config.ini");
                var existingDoorstop = Path.Combine(fullGameDir, "doorstop_config.ini");
                var iniTemplate = File.Exists(existingDoorstop)
                    ? File.ReadAllText(existingDoorstop)
                    : File.Exists(stagedDoorstop) ? File.ReadAllText(stagedDoorstop) : null;
                File.WriteAllText(existingDoorstop, DoorstopConfig.BuildIsolatedConfig(iniTemplate));
            }
            else
            {
                // Linux reads Doorstop's settings only from the launch's environment (GameLauncher): Steam's own
                // launch, without them, stays vanilla with nothing in the game folder but Silkbound\
                CopyFileIfExists(Path.Combine(staging, "libdoorstop.so"), Path.Combine(fullGameDir, GameLocator.LoaderRelativePath));
            }

            var stagedBepInEx = Path.Combine(staging, "BepInEx");
            CopyDirectory(stagedBepInEx, Path.Combine(isolatedRoot, "BepInEx"));
            CopyFileIfExists(Path.Combine(staging, "VERSION.txt"), Path.Combine(isolatedRoot, "VERSION.txt"));
            CopyFileIfExists(Path.Combine(staging, "INSTALL.txt"), Path.Combine(isolatedRoot, "INSTALL.txt"));
            foreach (var srcZip in Directory.GetFiles(staging, "SSMP-source-*.zip"))
            {
                File.Copy(srcZip, Path.Combine(isolatedRoot, Path.GetFileName(srcZip)), overwrite: true);
            }

            RestorePreservedFiles(preservedBackup, isolatedRoot);
            CleanupLegacySilkboundInGameRoot(fullGameDir);

            progress?.Report(new ProgressReport("done", "Silkbound installed cleanly.", 100));
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); } catch { }
        }
    }

    public static void RepairVanillaConfig(string gameDir)
    {
        if (!OperatingSystem.IsWindows()) return;   // Linux keeps no Doorstop file in the game folder
        var fullGameDir = Path.GetFullPath(gameDir);
        var current = GameLocator.InspectDirectory(fullGameDir, GameEdition.Custom);
        if (current is { IsTestMode: true })
        {
            throw new InvalidOperationException("Cannot modify Doorstop settings while Test mode (CoopProbe) is active.");
        }

        var iniPath = Path.Combine(fullGameDir, "doorstop_config.ini");
        var existing = File.Exists(iniPath) ? File.ReadAllText(iniPath) : null;
        File.WriteAllText(iniPath, DoorstopConfig.BuildIsolatedConfig(existing));
    }

    public static void Uninstall(string gameDir)
    {
        var fullGameDir = Path.GetFullPath(gameDir);
        if (GameLocator.IsGameRunningAt(fullGameDir))
        {
            throw new InvalidOperationException("Close Hollow Knight: Silksong before uninstalling Silkbound.");
        }

        var isolatedRoot = Path.Combine(fullGameDir, "Silkbound");
        if (Directory.Exists(isolatedRoot))
        {
            Directory.Delete(isolatedRoot, recursive: true);
        }

        foreach (var rootFile in new[] { "winhttp.dll", ".doorstop_version", "doorstop_config.ini" })
        {
            var path = Path.Combine(fullGameDir, rootFile);
            if (File.Exists(path)) File.Delete(path);
        }

        CleanupLegacySilkboundInGameRoot(fullGameDir);
        var rootVersion = Path.Combine(fullGameDir, "VERSION.txt");
        if (File.Exists(rootVersion) && File.ReadAllText(rootVersion).Contains("SilksongCoop", StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(rootVersion);
        }
    }

    private static void PreserveUserFiles(string gameDir, string isolatedRoot, string preservedBackup)
    {
        var legacyRoot = Path.Combine(gameDir, "BepInEx");
        var sources = new[] { Path.Combine(isolatedRoot, "BepInEx"), legacyRoot };

        foreach (var srcBase in sources)
        {
            var cfg = Path.Combine(srcBase, "config");
            if (Directory.Exists(cfg))
            {
                CopyDirectory(cfg, Path.Combine(preservedBackup, "config"), overwrite: false);
            }

            var marks = Path.Combine(srcBase, "plugins", "BossRule", "marks");
            if (Directory.Exists(marks))
            {
                CopyDirectory(marks, Path.Combine(preservedBackup, "marks"), overwrite: false);
            }
            // real-logs is the tester's own (tools\mode.ps1, in the old BepInEx, which stays): never copied, it can be GBs
        }
    }

    private static void RestorePreservedFiles(string preservedBackup, string isolatedRoot)
    {
        var dstBepInEx = Path.Combine(isolatedRoot, "BepInEx");
        var cfg = Path.Combine(preservedBackup, "config");
        if (Directory.Exists(cfg))
        {
            // BepInEx.cfg is the release's (0.3.33 and older shipped AppendLog = true, a log that never reset): the
            // mods' settings files are the player's
            File.Delete(Path.Combine(cfg, "BepInEx.cfg"));
            CopyDirectory(cfg, Path.Combine(dstBepInEx, "config"), overwrite: true);
        }

        var marks = Path.Combine(preservedBackup, "marks");
        if (Directory.Exists(marks))
        {
            CopyDirectory(marks, Path.Combine(dstBepInEx, "plugins", "BossRule", "marks"), overwrite: true);
        }
    }

    private static void CleanupLegacySilkboundInGameRoot(string fullGameDir)
    {
        var legacyBepInEx = Path.Combine(fullGameDir, "BepInEx");
        if (!Directory.Exists(legacyBepInEx)) return;

        foreach (var plugin in new[] { "SSMP", "BossRule" })
        {
            var p = Path.Combine(legacyBepInEx, "plugins", plugin);
            if (Directory.Exists(p)) Directory.Delete(p, recursive: true);
        }

        var rootVersion = Path.Combine(fullGameDir, "VERSION.txt");
        if (File.Exists(rootVersion) && File.ReadAllText(rootVersion).Contains("SilksongCoop", StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(rootVersion);
        }

        // The rest of the old BepInEx folder stays: it can hold more than plugins (the tester's parked CoopProbe,
        // its probe and test-marks folders, mod backups), and Doorstop no longer loads it.
    }

    private static void CopyFileIfExists(string src, string dst)
    {
        if (!File.Exists(src)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        File.Copy(src, dst, overwrite: true);
    }

    private static void CopyDirectory(string sourceDir, string destDir, bool overwrite = true)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, file);
            var target = Path.Combine(destDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (overwrite || !File.Exists(target))
            {
                File.Copy(file, target, overwrite: true);
            }
        }
    }
}
