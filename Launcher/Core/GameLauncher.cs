using System.Diagnostics;
using System.IO;

namespace SilkboundLauncher.Core;

/// <summary>
/// Launches Silksong in either Modded (Silkbound) or Vanilla mode for Steam and Game Pass installs.
/// </summary>
internal static class GameLauncher
{
    public static string PreloaderPath(string gameDir) =>
        Path.Combine(Path.GetFullPath(gameDir), "Silkbound", "BepInEx", "core", "BepInEx.Preloader.dll");

    public static string BuildDoorstopArguments(string gameDir) =>
        $"--doorstop-enabled true --doorstop-target-assembly \"{PreloaderPath(gameDir)}\"";

    /// <summary>
    /// Linux: Doorstop reads its settings only from the environment, as BepInEx's run_bepinex.sh sets them. The loader
    /// is preloaded by name from its folder on the library path, as that script does: the loader splits LD_PRELOAD at
    /// spaces too, and the game's folder has them ("Hollow Knight Silksong"). Whatever was already preloaded or on the
    /// library path (Steam's overlay, its runtime) stays after it.
    /// </summary>
    public static Dictionary<string, string> BuildLinuxDoorstopEnvironment(string gameDir, string? existingPreload, string? existingLibraryPath)
    {
        var loaderDir = Path.Combine(Path.GetFullPath(gameDir), "Silkbound");
        return new Dictionary<string, string>
        {
            ["LD_PRELOAD"] = string.IsNullOrEmpty(existingPreload) ? "libdoorstop.so" : $"libdoorstop.so:{existingPreload}",
            ["LD_LIBRARY_PATH"] = string.IsNullOrEmpty(existingLibraryPath) ? loaderDir : $"{loaderDir}:{existingLibraryPath}",
            ["DOORSTOP_ENABLED"] = "1",
            ["DOORSTOP_TARGET_ASSEMBLY"] = PreloaderPath(gameDir),
            ["DOORSTOP_IGNORE_DISABLED_ENV"] = "0",
            ["DOORSTOP_BOOT_CONFIG_OVERRIDE"] = "",
            ["DOORSTOP_MONO_DLL_SEARCH_PATH_OVERRIDE"] = "",
            ["DOORSTOP_MONO_DEBUG_ENABLED"] = "0",
            ["DOORSTOP_MONO_DEBUG_ADDRESS"] = "127.0.0.1:10000",
            ["DOORSTOP_MONO_DEBUG_SUSPEND"] = "0",
            ["DOORSTOP_CLR_RUNTIME_CORECLR_PATH"] = ".so",
            ["DOORSTOP_CLR_CORLIB_DIR"] = ""
        };
    }

    /// <summary>The Flatpak Steam's games live in its own folder and run inside its sandbox (its Steam, its saves).</summary>
    public static bool IsFlatpakSteamInstall(string gameDir) =>
        gameDir.Replace('\\', '/').Contains("/.var/app/com.valvesoftware.Steam/", StringComparison.Ordinal);

    public static async Task<string> LaunchAsync(DetectedGameInstall install, bool modded)
    {
        if (GameLocator.IsGameRunningAt(install.RootPath))
        {
            throw new InvalidOperationException("Hollow Knight: Silksong is already running.");
        }

        if (modded)
        {
            if (install.InstallKind == ModInstallKind.Vanilla)
            {
                throw new InvalidOperationException("Silkbound is not installed on this game copy yet.");
            }
            if (install.InstallKind == ModInstallKind.Legacy)
            {
                throw new InvalidOperationException(
                    "Legacy BepInEx install detected. Click Install / Update once to migrate into isolated Silkbound mode.");
            }
            var isolatedPreloader = PreloaderPath(install.RootPath);
            if (install.InstallKind == ModInstallKind.TestMode && !File.Exists(isolatedPreloader))
            {
                throw new InvalidOperationException(
                    "Test mode (CoopProbe) is using legacy BepInEx\\. Finish testing or install into Silkbound\\ before launching from here.");
            }
        }

        if (!OperatingSystem.IsWindows())
        {
            LaunchLinux(install, modded);
            return modded
                ? "Launched Hollow Knight: Silksong with Silkbound enabled."
                : "Launched vanilla Hollow Knight: Silksong.";
        }

        var iniPath = Path.Combine(install.RootPath, "doorstop_config.ini");
        if (File.Exists(iniPath))
        {
            // Always guarantee Doorstop starts disabled on disk before launch so Steam/Xbox stays vanilla.
            var text = File.ReadAllText(iniPath);
            if (DoorstopConfig.ReadEnabled(text))
            {
                File.WriteAllText(iniPath, DoorstopConfig.WithEnabled(text, false));
            }
        }

        if (install.Edition == GameEdition.GamePass)
        {
            return await LaunchGamePassAsync(install, modded);
        }

        LaunchSteam(install, modded);
        return modded
            ? "Launched Hollow Knight: Silksong with Silkbound enabled."
            : "Launched vanilla Hollow Knight: Silksong.";
    }

    private static void LaunchSteam(DetectedGameInstall install, bool modded)
    {
        if (!modded)
        {
            if (install.Edition == GameEdition.Steam)
            {
                try
                {
                    Process.Start(new ProcessStartInfo($"steam://rungameid/{GameLocator.SteamAppId}")
                    {
                        UseShellExecute = true
                    });
                    return;
                }
                catch
                {
                    // Fall back to direct executable with Doorstop disabled.
                }
            }

            Process.Start(new ProcessStartInfo(install.ExecutablePath)
            {
                WorkingDirectory = install.RootPath,
                UseShellExecute = true
            });
            return;
        }

        if (install.Edition == GameEdition.Steam)
        {
            var appIdFile = Path.Combine(install.RootPath, "steam_appid.txt");
            if (!File.Exists(appIdFile))
            {
                File.WriteAllText(appIdFile, GameLocator.SteamAppId);
            }
        }

        Process.Start(new ProcessStartInfo(install.ExecutablePath)
        {
            WorkingDirectory = install.RootPath,
            Arguments = BuildDoorstopArguments(install.RootPath),
            UseShellExecute = false
        });
    }

    /// <summary>
    /// Vanilla goes through Steam. Modded starts the game itself with Doorstop's environment, as the Windows launcher
    /// starts the exe with Doorstop's arguments: Steam (running) still signs the game in through steam_appid.txt, so
    /// the saves are the player's own. A Flatpak Steam's copy starts inside that Flatpak.
    /// </summary>
    private static void LaunchLinux(DetectedGameInstall install, bool modded)
    {
        if (!modded)
        {
            Process.Start(new ProcessStartInfo("xdg-open", $"steam://rungameid/{GameLocator.SteamAppId}") { UseShellExecute = false });
            return;
        }

        if (install.Edition is GameEdition.Steam or GameEdition.Custom)
        {
            var appIdFile = Path.Combine(install.RootPath, "steam_appid.txt");
            if (!File.Exists(appIdFile)) File.WriteAllText(appIdFile, GameLocator.SteamAppId);
        }

        var flatpak = IsFlatpakSteamInstall(install.RootPath);
        var env = flatpak
            ? BuildLinuxDoorstopEnvironment(install.RootPath, null, null)
            : BuildLinuxDoorstopEnvironment(install.RootPath,
                Environment.GetEnvironmentVariable("LD_PRELOAD"), Environment.GetEnvironmentVariable("LD_LIBRARY_PATH"));
        ProcessStartInfo psi;
        if (flatpak)
        {
            psi = new ProcessStartInfo("flatpak") { UseShellExecute = false, WorkingDirectory = install.RootPath };
            psi.ArgumentList.Add("run");
            foreach (var (key, value) in env) psi.ArgumentList.Add($"--env={key}={value}");
            psi.ArgumentList.Add($"--command={install.ExecutablePath}");
            psi.ArgumentList.Add("com.valvesoftware.Steam");
        }
        else
        {
            psi = new ProcessStartInfo(install.ExecutablePath) { UseShellExecute = false, WorkingDirectory = install.RootPath };
            foreach (var (key, value) in env) psi.Environment[key] = value;
        }
        Process.Start(psi);
    }

    private static async Task<string> LaunchGamePassAsync(DetectedGameInstall install, bool modded)
    {
        var pfn = install.PackageFamilyName ?? "TeamCherry.HollowKnightSilksong_y4jvztpgccj42";
        var appId = install.PackageAppId ?? GameLocator.GamePassDefaultAppId;

        if (!modded)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $@"shell:AppsFolder\{pfn}!{appId}")
            {
                UseShellExecute = true
            });
            return "Launched vanilla Xbox Game Pass Silksong.";
        }

        // Primary: DesktopPackage invocation with Doorstop CLI args (doorstop_config.ini stays enabled=false).
        var doorstopArgs = BuildDoorstopArguments(install.RootPath).Replace("'", "''");
        var psCommand =
            $"Invoke-CommandInDesktopPackage -PackageFamilyName '{pfn}' -AppId '{appId}' " +
            $"-Command '{install.ExecutablePath.Replace("'", "''")}' -Args '{doorstopArgs}'";

        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -Command \"{psCommand.Replace("\"", "\\\"")}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };

        using var proc = Process.Start(psi);
        if (proc != null)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await proc.WaitForExitAsync(cts.Token);
                if (proc.ExitCode == 0)
                {
                    return "Launched Xbox Game Pass Silksong with Silkbound enabled.";
                }
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(); } catch { }
            }
        }

        // Fallback when Invoke-CommandInDesktopPackage is blocked on a PC:
        // temporarily flip enabled=true, launch AppsFolder app, then restore enabled=false after Doorstop boots.
        var iniPath = Path.Combine(install.RootPath, "doorstop_config.ini");
        if (!File.Exists(iniPath))
        {
            throw new InvalidOperationException("doorstop_config.ini is missing; reinstall Silkbound first.");
        }

        var originalIni = File.ReadAllText(iniPath);
        try
        {
            File.WriteAllText(iniPath, DoorstopConfig.WithEnabled(originalIni, true));
            Process.Start(new ProcessStartInfo("explorer.exe", $@"shell:AppsFolder\{pfn}!{appId}")
            {
                UseShellExecute = true
            });

            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline && !GameLocator.IsGameRunningAt(install.RootPath))
            {
                await Task.Delay(350);
            }
            await Task.Delay(1500);
        }
        finally
        {
            File.WriteAllText(iniPath, DoorstopConfig.WithEnabled(originalIni, false));
        }

        return "Launched Xbox Game Pass Silksong with Silkbound (temporary Doorstop toggle restored to vanilla-safe).";
    }
}
