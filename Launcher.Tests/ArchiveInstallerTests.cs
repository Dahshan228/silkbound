using System.IO;
using System.IO.Compression;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class ArchiveInstallerTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "SilkboundInstallerTests_" + Guid.NewGuid().ToString("N"));

    public ArchiveInstallerTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }

    [Fact]
    public void DetectArchivePrefix_SupportsFlatAndWrappedZipsAndRejectsInvalid()
    {
        var flat = new[]
        {
            "winhttp.dll",
            "BepInEx/core/BepInEx.Preloader.dll",
            "BepInEx/plugins/SSMP/SSMP.dll",
            "BepInEx/plugins/BossRule/BossRule.dll"
        };
        Assert.Equal("", ArchiveInstaller.DetectArchivePrefix(flat));

        var wrapped = flat.Select(f => "SilksongCoop-0.3.29/" + f);
        Assert.Equal("SilksongCoop-0.3.29/", ArchiveInstaller.DetectArchivePrefix(wrapped));

        Assert.Null(ArchiveInstaller.DetectArchivePrefix(["winhttp.dll", "readme.txt"]));
    }

    [Fact]
    public void InstallFromZip_IsolatesModKeepsVanillaDoorstopPreservesConfigAndUninstallsCleanly()
    {
        var gameDir = Path.Combine(_tempRoot, "Silksong");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "exe");

        // Pre-existing legacy config & third-party plugin & marks
        var legacyCfg = Path.Combine(gameDir, "BepInEx", "config");
        var legacyMarks = Path.Combine(gameDir, "BepInEx", "plugins", "BossRule", "marks", "m1");
        var otherPlugin = Path.Combine(gameDir, "BepInEx", "plugins", "OtherMod");
        Directory.CreateDirectory(legacyCfg);
        Directory.CreateDirectory(legacyMarks);
        Directory.CreateDirectory(otherPlugin);
        File.WriteAllText(Path.Combine(legacyCfg, "BepInEx.cfg"), "custom-cfg");
        File.WriteAllText(Path.Combine(legacyCfg, "bossrule.cfg"), "player-settings");
        File.WriteAllText(Path.Combine(legacyMarks, "shot.png"), "png");
        File.WriteAllText(Path.Combine(otherPlugin, "Other.dll"), "other");
        Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins", "SSMP"));
        File.WriteAllText(Path.Combine(gameDir, "BepInEx", "plugins", "SSMP", "SSMP.dll"), "old-ssmp");
        File.WriteAllText(Path.Combine(gameDir, "VERSION.txt"), "SilksongCoop 0.3.28\nRelease");

        var zipPath = CreateMockReleaseZip("0.3.29");

        ArchiveInstaller.InstallFromZip(zipPath, gameDir);

        // Steam launches stay vanilla: doorstop_config.ini has enabled = false
        var ini = File.ReadAllText(Path.Combine(gameDir, "doorstop_config.ini"));
        Assert.False(DoorstopConfig.ReadEnabled(ini));
        Assert.Equal(DoorstopConfig.DefaultTargetAssembly, DoorstopConfig.ReadTargetAssembly(ini));

        // Isolated runtime created + old config & marks preserved
        Assert.True(File.Exists(Path.Combine(gameDir, "winhttp.dll")));
        Assert.True(File.Exists(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "BossRule", "BossRule.dll")));
        Assert.True(File.Exists(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "SSMP", "SSMP.dll")));
        // the mods' settings are the player's; BepInEx.cfg is the release's (0.3.33 and older shipped AppendLog = true,
        // a log that grew every session: an update must be able to fix it)
        Assert.Equal("player-settings", File.ReadAllText(Path.Combine(gameDir, "Silkbound", "BepInEx", "config", "bossrule.cfg")));
        Assert.Equal("default-cfg", File.ReadAllText(Path.Combine(gameDir, "Silkbound", "BepInEx", "config", "BepInEx.cfg")));
        Assert.Equal("png", File.ReadAllText(Path.Combine(gameDir, "Silkbound", "BepInEx", "plugins", "BossRule", "marks", "m1", "shot.png")));

        // Legacy Silkbound files cleaned while unrelated plugin stays untouched
        Assert.False(Directory.Exists(Path.Combine(gameDir, "BepInEx", "plugins", "SSMP")));
        Assert.True(File.Exists(Path.Combine(otherPlugin, "Other.dll")));

        // Uninstall removes Silkbound & Doorstop files, leaves game exe & other mod intact
        ArchiveInstaller.Uninstall(gameDir);
        Assert.False(Directory.Exists(Path.Combine(gameDir, "Silkbound")));
        Assert.False(File.Exists(Path.Combine(gameDir, "winhttp.dll")));
        Assert.False(File.Exists(Path.Combine(gameDir, "doorstop_config.ini")));
        Assert.True(File.Exists(Path.Combine(gameDir, GameLocator.SilksongExeName)));
    }

    [Fact]
    public void InstallFromZip_KeepsTheOldBepInExFolderWhenOnlySilkboundPluginsWereInIt()
    {
        // A copy the tester's tools keep in Play mode: only SSMP and BossRule in plugins, the rest beside them
        var gameDir = Path.Combine(_tempRoot, "PlayCopy");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "exe");
        var bepInEx = Path.Combine(gameDir, "BepInEx");
        foreach (var plugin in new[] { "SSMP", "BossRule" }) Directory.CreateDirectory(Path.Combine(bepInEx, "plugins", plugin));
        var parked = Path.Combine(bepInEx, "plugins-test-off", "CoopProbe");
        var probeDir = Path.Combine(bepInEx, "coopprobe");
        var testMarks = Path.Combine(bepInEx, "test-marks");
        foreach (var dir in new[] { parked, probeDir, testMarks }) Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(parked, "CoopProbe.dll"), "probe");

        ArchiveInstaller.InstallFromZip(CreateMockReleaseZip("0.3.30"), gameDir);

        Assert.True(File.Exists(Path.Combine(parked, "CoopProbe.dll")));
        Assert.True(Directory.Exists(probeDir));
        Assert.True(Directory.Exists(testMarks));
        Assert.False(Directory.Exists(Path.Combine(bepInEx, "plugins", "SSMP")));
    }

    [Fact]
    public void InstallFromZip_LeavesTheTestersKeptLogsWhereTheyAre()
    {
        // tools\mode.ps1 keeps old logs in <game>\BepInEx\real-logs (30 GB on the dev PC): copying them into
        // Silkbound\ and through the staging folder held the install at 75% for minutes
        var gameDir = Path.Combine(_tempRoot, "KeptLogs");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "exe");
        var keptLogs = Path.Combine(gameDir, "BepInEx", "real-logs");
        Directory.CreateDirectory(keptLogs);
        File.WriteAllText(Path.Combine(keptLogs, "20261204-195849.log"), "log");

        ArchiveInstaller.InstallFromZip(CreateMockReleaseZip("0.3.33"), gameDir);

        Assert.True(File.Exists(Path.Combine(keptLogs, "20261204-195849.log")));
        Assert.False(Directory.Exists(Path.Combine(gameDir, "Silkbound", "BepInEx", "real-logs")));
    }

    [Fact]
    public void InstallFromZip_BlocksTestModeUnlessConfirmed()
    {
        var gameDir = Path.Combine(_tempRoot, "TestCopy");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "exe");
        Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins", "CoopProbe"));

        var zipPath = CreateMockReleaseZip("0.3.29");

        Assert.Throws<InvalidOperationException>(() => ArchiveInstaller.InstallFromZip(zipPath, gameDir, allowOverwriteTestMode: false));
        ArchiveInstaller.InstallFromZip(zipPath, gameDir, allowOverwriteTestMode: true);
        Assert.True(File.Exists(Path.Combine(gameDir, "Silkbound", "VERSION.txt")));
    }

    private string CreateMockReleaseZip(string version)
    {
        var zipPath = Path.Combine(_tempRoot, $"SilksongCoop-{version}.zip");
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        AddEntry(archive, "winhttp.dll", "winhttp");
        AddEntry(archive, ".doorstop_version", "4.4.1");
        AddEntry(archive, "doorstop_config.ini", "[General]\nenabled = true\ntarget_assembly=BepInEx\\core\\BepInEx.Preloader.dll\n");
        AddEntry(archive, "VERSION.txt", $"SilksongCoop {version}\nSSMP and BossRule");
        AddEntry(archive, "BepInEx/core/BepInEx.Preloader.dll", "preloader");
        AddEntry(archive, "BepInEx/config/BepInEx.cfg", "default-cfg");
        AddEntry(archive, "BepInEx/plugins/SSMP/SSMP.dll", "ssmp");
        AddEntry(archive, "BepInEx/plugins/BossRule/BossRule.dll", "bossrule");
        return zipPath;
    }

    private static void AddEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }
}
