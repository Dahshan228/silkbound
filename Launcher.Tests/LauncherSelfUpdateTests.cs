using System.Security.Cryptography;
using System.Text;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class LauncherSelfUpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("silkbound-selfupdate-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static ReleaseInfo Release(string tag, ReleaseAssetInfo? launcher) =>
        new(tag, tag.TrimStart('v'), tag, null, "", false,
            new ReleaseAssetInfo($"SilksongCoop-{tag}.zip", "https://example/zip", 1), launcher);

    private static ReleaseAssetInfo Launcher(string? sha256) =>
        new("SilkboundLauncher.exe", "https://example/exe", 2, sha256);

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    [Fact]
    public void Updates_to_the_newest_releases_launcher_when_its_file_differs()
    {
        var newest = Launcher("bbbb");
        var releases = new[] { Release("v0.3.33", null), Release("v0.3.32", newest), Release("v0.3.31", Launcher("aaaa")) };

        Assert.Same(newest, LauncherSelfUpdate.Pick(releases, "aaaa"));
        Assert.Null(LauncherSelfUpdate.Pick(releases, "bbbb"));
        Assert.Null(LauncherSelfUpdate.Pick([Release("v0.3.31", null)], "aaaa"));
    }

    // without GitHub's digest the download could not be checked
    [Fact]
    public void Never_updates_to_a_launcher_it_cannot_check() =>
        Assert.Null(LauncherSelfUpdate.Pick([Release("v0.3.32", Launcher(null))], "aaaa"));

    [Fact]
    public void Install_swaps_the_launcher_and_keeps_the_old_one_aside()
    {
        var exe = Write("SilkboundLauncher.exe", "old");
        var downloaded = Write("downloads/SilkboundLauncher.exe", "new");

        LauncherSelfUpdate.Install(downloaded, Launcher(Sha256("new")), exe);

        Assert.Equal("new", File.ReadAllText(exe));
        Assert.Equal("old", File.ReadAllText(exe + ".old"));
        Assert.Equal(Sha256("new"), LauncherSelfUpdate.Sha256Of(exe));

        LauncherSelfUpdate.CleanUp(exe);
        Assert.False(File.Exists(exe + ".old"));
    }

    [Fact]
    public void Install_refuses_a_download_that_is_not_the_releases_file()
    {
        var exe = Write("SilkboundLauncher.exe", "old");
        var downloaded = Write("downloads/SilkboundLauncher.exe", "cut short");

        Assert.Throws<InvalidDataException>(() => LauncherSelfUpdate.Install(downloaded, Launcher(Sha256("new")), exe));
        Assert.Equal("old", File.ReadAllText(exe));
        Assert.False(File.Exists(downloaded));
    }

    [Fact]
    public void A_failed_swap_puts_the_old_launcher_back()
    {
        var exe = Write("SilkboundLauncher.exe", "old");

        Assert.ThrowsAny<IOException>(() => LauncherSelfUpdate.Swap(Path.Combine(_dir, "gone.exe"), exe));
        Assert.Equal("old", File.ReadAllText(exe));
        Assert.False(File.Exists(exe + ".old"));
    }

    // a launcher built from this repo (dotnet run, publish.ps1) is the developer's: never swapped for a release's
    [Fact]
    public void Leaves_a_launcher_built_in_the_source_tree_alone()
    {
        Write("Launcher/SilkboundLauncher.csproj", "<Project/>");
        Assert.True(LauncherSelfUpdate.IsDevBuild(Write("Launcher/publish/SilkboundLauncher.exe", "")));
        Assert.True(LauncherSelfUpdate.IsDevBuild(Write("Launcher/bin/Release/net9.0-windows/win-x64/SilkboundLauncher.exe", "")));
        Assert.False(LauncherSelfUpdate.IsDevBuild(Write("Downloads/SilkboundLauncher.exe", "")));
    }
}
