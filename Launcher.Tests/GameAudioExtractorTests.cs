using System.IO;
using System.Text;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class GameAudioExtractorTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "SilkboundAudioTests_" + Guid.NewGuid().ToString("N"));

    public GameAudioExtractorTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }

    [Fact]
    public void GetCachedAudioFiles_ReturnsEmptyWhenDirectoryMissing()
    {
        var missing = Path.Combine(_tempRoot, "missing");
        var files = GameAudioExtractor.GetCachedAudioFiles(missing);
        Assert.Empty(files);
    }

    [Fact]
    public void GetCachedAudioFiles_MapsValidWavFilesAndSkipsHeaderOnlyOrUnrelatedFiles()
    {
        var validWav = new byte[64];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(validWav, 0);
        File.WriteAllBytes(Path.Combine(_tempRoot, "select.wav"), validWav);
        File.WriteAllBytes(Path.Combine(_tempRoot, "submit.wav"), validWav);
        File.WriteAllBytes(Path.Combine(_tempRoot, "cancel.wav"), new byte[44]); // header-only, no PCM frames
        File.WriteAllBytes(Path.Combine(_tempRoot, "select.ogg"), validWav);   // legacy ogg ignored once wav is used
        File.WriteAllBytes(Path.Combine(_tempRoot, "unrelated.wav"), validWav);

        var files = GameAudioExtractor.GetCachedAudioFiles(_tempRoot);

        Assert.Equal(2, files.Count);
        Assert.Equal(Path.Combine(_tempRoot, "select.wav"), files["select"]);
        Assert.Equal(Path.Combine(_tempRoot, "submit.wav"), files["submit"]);
        Assert.False(files.ContainsKey("cancel"));
        Assert.False(files.ContainsKey("unrelated"));
    }

    [Fact]
    public void DecodeFsb5Sample_AndDecodeOggToWav_ReturnNullForEmptyOrInvalidBytes()
    {
        Assert.Null(GameAudioExtractor.DecodeFsb5Sample([]));
        Assert.Null(GameAudioExtractor.DecodeFsb5Sample(Encoding.ASCII.GetBytes("not an fsb5 bank")));
        Assert.Null(GameAudioExtractor.DecodeOggToWav([]));
    }

    [Fact]
    public void EnsureExtracted_ReturnsEmptyForMissingGameRoots()
    {
        var missingRoot = Path.Combine(_tempRoot, "no-such-game");
        var cacheDir = Path.Combine(_tempRoot, "cache");

        var files = GameAudioExtractor.EnsureExtracted([missingRoot], cacheDir);

        Assert.Empty(files);
    }

    [Fact]
    public void EnsureExtracted_ExtractsPcmWavClipsToCache_WhenLocalGameBundlePresent()
    {
        const string steamRoot = @"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong";
        var uiBundle = Path.Combine(
            steamRoot,
            "Hollow Knight Silksong_Data",
            "StreamingAssets",
            "aa",
            "StandaloneWindows64",
            "sfxstatic_assets_ui.bundle");

        if (!File.Exists(uiBundle))
        {
            return;
        }

        var cacheDir = Path.Combine(_tempRoot, "audio-cache");
        var files = GameAudioExtractor.EnsureExtracted([steamRoot], cacheDir);

        string[] expectedRoles = ["select", "slider", "submit", "cancel"];
        foreach (var role in expectedRoles)
        {
            Assert.True(files.TryGetValue(role, out var fullPath), $"Missing role {role}");
            Assert.EndsWith(".wav", fullPath);
            Assert.True(File.Exists(fullPath));
            var bytes = File.ReadAllBytes(fullPath);
            Assert.True(bytes.Length > 1000, $"Expected > 1000 bytes for {role}, got {bytes.Length}");
            Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal("WAVE", Encoding.ASCII.GetString(bytes, 8, 4));
        }
    }
}
