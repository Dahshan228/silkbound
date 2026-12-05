using System.IO;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class GameLocatorTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "SilkboundLocatorTests_" + Guid.NewGuid().ToString("N"));

    public GameLocatorTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }

    [Fact]
    public void ParseSteamLibraryFolders_ExtractsUnescapedPaths()
    {
        const string vdf = """
            "libraryfolders"
            {
                "0"
                {
                    "path"		"C:\\Program Files (x86)\\Steam"
                }
                "1"
                {
                    "path"		"D:\\SteamLibrary"
                }
            }
            """;

        var paths = GameLocator.ParseSteamLibraryFolders(vdf);
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"], paths);
    }

    [Fact]
    public void ParseAppManifest_ExtractsInstallDirAndBuildId()
    {
        const string acf = """
            "AppState"
            {
                "appid"		"1030300"
                "installdir"		"Hollow Knight Silksong"
                "buildid"		"22479045"
            }
            """;

        var (installDir, buildId) = GameLocator.ParseAppManifest(acf);
        Assert.Equal("Hollow Knight Silksong", installDir);
        Assert.Equal("22479045", buildId);
    }

    [Fact]
    public void InspectDirectory_ClassifiesVanillaIsolatedLegacyAndTestMode()
    {
        var gameDir = Path.Combine(_tempRoot, "Game");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "");

        var vanilla = GameLocator.InspectDirectory(gameDir, GameEdition.Steam, isRunningOverride: false);
        Assert.NotNull(vanilla);
        Assert.Equal(ModInstallKind.Vanilla, vanilla!.InstallKind);

        // Legacy install
        Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins", "BossRule"));
        File.WriteAllText(Path.Combine(gameDir, "BepInEx", "plugins", "BossRule", "BossRule.dll"), "");
        File.WriteAllText(Path.Combine(gameDir, "VERSION.txt"), "SilksongCoop 0.3.28\nRelease");
        var legacy = GameLocator.InspectDirectory(gameDir, GameEdition.Steam, isRunningOverride: false);
        Assert.Equal(ModInstallKind.Legacy, legacy!.InstallKind);
        Assert.Equal("0.3.28", legacy.InstalledVersion);

        // Isolated install
        File.WriteAllText(Path.Combine(gameDir, "winhttp.dll"), "");
        File.WriteAllText(Path.Combine(gameDir, "doorstop_config.ini"), DoorstopConfig.BuildIsolatedConfig(null));
        Directory.CreateDirectory(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "BossRule"));
        Directory.CreateDirectory(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "SSMP"));
        File.WriteAllText(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "BossRule", "BossRule.dll"), "");
        File.WriteAllText(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "SSMP", "SSMP.dll"), "");
        File.WriteAllText(Path.Combine(gameDir, "Silkbound", "VERSION.txt"), "SilksongCoop 0.3.29\nSSMP and BossRule");

        var isolated = GameLocator.InspectDirectory(gameDir, GameEdition.Steam, isRunningOverride: false);
        Assert.Equal(ModInstallKind.Isolated, isolated!.InstallKind);
        Assert.Equal("0.3.29", isolated.InstalledVersion);
        Assert.False(isolated.DoorstopEnabledByDefault);

        // Test mode detection via CoopProbe
        Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins", "CoopProbe"));
        var testMode = GameLocator.InspectDirectory(gameDir, GameEdition.Steam, isRunningOverride: false);
        Assert.Equal(ModInstallKind.TestMode, testMode!.InstallKind);
        Assert.True(testMode.IsTestMode);
    }
}
