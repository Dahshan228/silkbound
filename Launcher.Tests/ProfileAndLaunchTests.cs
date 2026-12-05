using System.IO;
using System.Text.Json.Nodes;
using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class ProfileAndLaunchTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "SilkboundProfileTests_" + Guid.NewGuid().ToString("N"));

    public ProfileAndLaunchTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }

    [Fact]
    public void SaveProfile_UpdatesIdentityAndPreservesExistingSettings()
    {
        var path = Path.Combine(_tempRoot, "12345", "ssmp", "modsettings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
            {
              "AuthKey": "KEEP-THIS-KEY",
              "ConnectPort": 26960,
              "Username": "OldName",
              "DressColor": 0,
              "ServerSettings": {
                "BossHealthPerPlayer": 50
              }
            }
            """);

        ProfileSettingsService.Save(path, "Hornet!@#99", 5);

        var loaded = ProfileSettingsService.Load(GameEdition.Steam, explicitPath: path);
        Assert.Equal("Hornet99", loaded.Username);
        Assert.Equal(5, loaded.DressColor);

        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("KEEP-THIS-KEY", json["AuthKey"]!.GetValue<string>());
        Assert.Equal(26960, json["ConnectPort"]!.GetValue<int>());
        Assert.Equal(50, json["ServerSettings"]!["BossHealthPerPlayer"]!.GetValue<int>());
    }

    [Fact]
    public void BuildDoorstopArguments_EnablesDoorstopAndPointsAtIsolatedPreloader()
    {
        var args = GameLauncher.BuildDoorstopArguments(@"C:\Games\Hollow Knight Silksong");
        Assert.Equal(
            "--doorstop-enabled true --doorstop-target-assembly \"C:\\Games\\Hollow Knight Silksong\\Silkbound\\BepInEx\\core\\BepInEx.Preloader.dll\"",
            args);
    }
}
