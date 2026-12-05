using System.IO;
using System.IO.Compression;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class SaveBackupAndNotesTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "SilkboundPeakTests_" + Guid.NewGuid().ToString("N"));

    public SaveBackupAndNotesTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }

    [Fact]
    public void CreateBackup_ArchivesSaveFilesSkipsLogsAndFindsLatest()
    {
        var savesDir = Path.Combine(_tempRoot, "Saves");
        var backupsDir = Path.Combine(_tempRoot, "Backups");
        Directory.CreateDirectory(Path.Combine(savesDir, "899720126", "ssmp"));
        File.WriteAllText(Path.Combine(savesDir, "899720126", "user1.dat"), "save-data");
        File.WriteAllText(Path.Combine(savesDir, "899720126", "ssmp", "modsettings.json"), "{}");
        File.WriteAllText(Path.Combine(savesDir, "Player.log"), "skip-me");
        File.WriteAllText(Path.Combine(savesDir, "temp.tmp"), "skip-me-too");

        var result = SaveBackupService.CreateBackup(savesDir, backupsDir);

        Assert.Equal(2, result.FileCount);
        Assert.True(File.Exists(result.ZipPath));
        using (var zip = ZipFile.OpenRead(result.ZipPath))
        {
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("899720126/user1.dat", names);
            Assert.Contains("899720126/ssmp/modsettings.json", names);
            Assert.DoesNotContain("Player.log", names);
        }

        var latest = SaveBackupService.GetLatestBackup(backupsDir);
        Assert.NotNull(latest);
        Assert.Equal(result.ZipPath, latest!.ZipPath);
    }

    [Fact]
    public void MergeWithGitHubReleases_ExtractsBulletsAndOrdersNewestFirst()
    {
        var ghReleases = new List<ReleaseInfo>
        {
            new("v0.3.30", "0.3.30", "Launcher Ready", DateTimeOffset.Parse("2026-12-02T00:00:00Z"),
                "## Highlights\n- **Added** standalone Silkbound Launcher.\n- Fixed `bell_eater` sync.\n",
                false, new ReleaseAssetInfo("SilksongCoop-0.3.30.zip", "https://example/0.3.30.zip", 5_000_000))
        };

        var merged = PatchNotesCatalog.MergeWithGitHubReleases(ghReleases);

        Assert.Equal("0.3.30", merged[0].Version);
        Assert.Equal("GitHub", merged[0].Source);
        Assert.Equal(["Added standalone Silkbound Launcher.", "Fixed bell_eater sync."], merged[0].Highlights);
        Assert.Single(merged);
    }

    // release notes wrap their bullets: the launcher showed "with both installed, the" and dropped the rest
    [Fact]
    public void ParseGitHubHighlights_KeepsAWrappedBulletWhole()
    {
        var body = "## What's new\n\n- **Own plugin id.** With both installed, the\n  official one runs.\n- Paths use `/`.\n\n---\nfooter\n";

        Assert.Equal(["Own plugin id. With both installed, the official one runs.", "Paths use /."],
            PatchNotesCatalog.ParseGitHubHighlights(body));
    }

    [Fact]
    public void RepairVanillaConfig_ForcesEnabledFalseAndBlocksTestMode()
    {
        var gameDir = Path.Combine(_tempRoot, "Game");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "exe");
        File.WriteAllText(Path.Combine(gameDir, "doorstop_config.ini"), "[General]\nenabled = true\ntarget_assembly = old.dll\n");

        ArchiveInstaller.RepairVanillaConfig(gameDir);
        var fixedIni = File.ReadAllText(Path.Combine(gameDir, "doorstop_config.ini"));
        Assert.False(DoorstopConfig.ReadEnabled(fixedIni));
        Assert.Equal(DoorstopConfig.DefaultTargetAssembly, DoorstopConfig.ReadTargetAssembly(fixedIni));

        Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins", "CoopProbe"));
        Assert.Throws<InvalidOperationException>(() => ArchiveInstaller.RepairVanillaConfig(gameDir));
    }

    [Fact]
    public async Task LaunchAsync_RejectsLegacyTestModeWithoutIsolatedPreloader()
    {
        var gameDir = Path.Combine(_tempRoot, "TestGame");
        Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins", "CoopProbe"));
        File.WriteAllText(Path.Combine(gameDir, GameLocator.SilksongExeName), "exe");

        var inspected = GameLocator.InspectDirectory(gameDir, GameEdition.Steam, isRunningOverride: false)!;
        Assert.Equal(ModInstallKind.TestMode, inspected.InstallKind);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => GameLauncher.LaunchAsync(inspected, modded: true));
        Assert.Contains("Test mode", ex.Message);
    }
}
