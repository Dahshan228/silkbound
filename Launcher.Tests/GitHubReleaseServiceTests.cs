using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class GitHubReleaseServiceTests
{
    // a release asset's API url gives its JSON details unless asked for the file; asked so only with a token, the
    // launcher installed a 1.5 KB JSON "zip" from the public repo
    [Theory]
    [InlineData(null)]
    [InlineData("token")]
    public void DownloadRequest_AsksForTheFileItself(string? token)
    {
        var asset = new ReleaseAssetInfo("SilksongCoop-0.3.31.zip",
            "https://api.github.com/repos/Dahshan228/silkbound/releases/assets/835335479", 5393068);
        using var request = GitHubReleaseService.DownloadRequest(asset, token);
        Assert.Contains(request.Headers.Accept, a => a.MediaType == "application/octet-stream");
        Assert.Equal(token != null, request.Headers.Authorization != null);
    }

    [Fact]
    public void CompareVersions_OrdersNumericVersionsCorrectly()
    {
        Assert.True(GitHubReleaseService.CompareVersions("v0.3.30", "0.3.29") > 0);
        Assert.True(GitHubReleaseService.CompareVersions("0.3.29", "0.3.29") == 0);
        Assert.True(GitHubReleaseService.CompareVersions("0.3.28", "0.3.29") < 0);
    }

    [Fact]
    public void ParseReleasesJson_SkipsDraftsAndSourceZipsAndPicksModZip()
    {
        const string json = """
            [
              {
                "tag_name": "v0.3.30-draft",
                "name": "Draft",
                "draft": true,
                "prerelease": false,
                "assets": [
                  { "name": "SilksongCoop-0.3.30.zip", "browser_download_url": "https://example/0.3.30.zip", "size": 5000000 }
                ]
              },
              {
                "tag_name": "v0.3.28",
                "name": "Silksong Style Menu",
                "draft": false,
                "prerelease": false,
                "published_at": "2026-11-27T12:00:00Z",
                "assets": [
                  { "name": "SilksongCoop-0.3.28.zip", "browser_download_url": "https://example/0.3.28.zip", "size": 5000000 }
                ]
              },
              {
                "tag_name": "v0.3.29",
                "name": "Controller Host Fixes",
                "draft": false,
                "prerelease": false,
                "published_at": "2026-12-01T02:50:00Z",
                "assets": [
                  { "name": "SSMP-source-188f77e.zip", "browser_download_url": "https://example/src.zip", "size": 1000000 },
                  { "name": "SilksongCoop-0.3.29.zip", "url": "https://api.github.com/assets/2", "browser_download_url": "https://example/0.3.29.zip", "size": 5100000 }
                ]
              }
            ]
            """;

        var releases = GitHubReleaseService.ParseReleasesJson(json);

        Assert.Equal(2, releases.Count);
        Assert.Equal("0.3.29", releases[0].Version);
        Assert.Equal("SilksongCoop-0.3.29.zip", releases[0].ZipAsset.Name);
        Assert.Equal("0.3.28", releases[1].Version);
    }

    // the launcher listed after the mod zip (the mod zip's pick stopped looking), with GitHub's digest of the file
    [Fact]
    public void ParseReleasesJson_FindsTheLauncherAndItsDigest()
    {
        const string json = """
            [
              {
                "tag_name": "v0.3.32",
                "assets": [
                  { "name": "SilksongCoop-0.3.32.zip", "url": "https://api.github.com/assets/1", "size": 5000000, "digest": "sha256:aa11" },
                  { "name": "SilkboundLauncher.exe", "url": "https://api.github.com/assets/2", "size": 137000000, "digest": "sha256:BB22" }
                ]
              },
              {
                "tag_name": "v0.3.31",
                "assets": [ { "name": "SilksongCoop-0.3.31.zip", "url": "https://api.github.com/assets/3", "size": 5000000 } ]
              }
            ]
            """;

        var releases = GitHubReleaseService.ParseReleasesJson(json);

        Assert.Equal("SilksongCoop-0.3.32.zip", releases[0].ZipAsset.Name);
        Assert.Equal(new ReleaseAssetInfo("SilkboundLauncher.exe", "https://api.github.com/assets/2", 137000000, "bb22"),
            releases[0].LauncherAsset);
        Assert.Null(releases[1].LauncherAsset);
    }
}
