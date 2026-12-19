using System.IO;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

/// <summary>The Linux launcher's own logic, plain enough to check on any system.</summary>
public class LinuxLaunchTests
{
    private const string Game = "/home/player/.local/share/Steam/steamapps/common/Hollow Knight Silksong";

    [Fact]
    public void DoorstopEnvironment_PreloadsByNameFromTheLibraryPath()
    {
        // the loader splits LD_PRELOAD at spaces: a full path into "Hollow Knight Silksong" never loaded (2026-12-18)
        var env = GameLauncher.BuildLinuxDoorstopEnvironment(Game, null, null);

        Assert.Equal("libdoorstop.so", env["LD_PRELOAD"]);
        Assert.DoesNotContain(' ', env["LD_PRELOAD"]);
        Assert.Equal(Path.Combine(Path.GetFullPath(Game), "Silkbound"), env["LD_LIBRARY_PATH"]);
        Assert.Equal("1", env["DOORSTOP_ENABLED"]);
        Assert.Equal(GameLauncher.PreloaderPath(Game), env["DOORSTOP_TARGET_ASSEMBLY"]);
        Assert.EndsWith(Path.Combine("Silkbound", "BepInEx", "core", "BepInEx.Preloader.dll"), env["DOORSTOP_TARGET_ASSEMBLY"]);
    }

    [Fact]
    public void DoorstopEnvironment_KeepsWhatWasAlreadyPreloadedAfterIt()
    {
        var env = GameLauncher.BuildLinuxDoorstopEnvironment(Game, "/steam/gameoverlayrenderer.so", "/steam/runtime/lib");

        Assert.Equal("libdoorstop.so:/steam/gameoverlayrenderer.so", env["LD_PRELOAD"]);
        Assert.Equal(Path.Combine(Path.GetFullPath(Game), "Silkbound") + ":/steam/runtime/lib", env["LD_LIBRARY_PATH"]);
    }

    [Fact]
    public void FlatpakSteamInstall_IsToldApartByItsFolder()
    {
        Assert.True(GameLauncher.IsFlatpakSteamInstall(
            "/home/player/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/Hollow Knight Silksong"));
        Assert.False(GameLauncher.IsFlatpakSteamInstall(Game));
    }

    [Fact]
    public void LinuxSteamRoots_CoverTheNativePackageFlatpakAndSnap()
    {
        var roots = GameLocator.LinuxSteamRootCandidates("/home/player").Select(p => p.Replace('\\', '/')).ToList();

        Assert.Contains("/home/player/.local/share/Steam", roots);
        Assert.Contains("/home/player/.steam/steam", roots);
        Assert.Contains("/home/player/.var/app/com.valvesoftware.Steam/.local/share/Steam", roots);
        Assert.Contains("/home/player/snap/steam/common/.local/share/Steam", roots);
    }
}
