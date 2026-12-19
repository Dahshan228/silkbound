using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SilkboundLauncher.Core;

/// <summary>
/// Reads and updates player identity (<c>Username</c> and <c>DressColor</c>) inside SSMP's
/// <c>modsettings.json</c> while preserving all other fields intact.
/// </summary>
internal static class ProfileSettingsService
{
    public static readonly IReadOnlyList<DressColorOption> DressColors =
    [
        new(0, "Red", "#c93b44"),
        new(1, "Orange", "#df6e30"),
        new(2, "Gold", "#d9aa3c"),
        new(3, "Green", "#4ca35d"),
        new(4, "Teal", "#38a49c"),
        new(5, "Blue", "#487fd2"),
        new(6, "Purple", "#8d58c8"),
        new(7, "Pink", "#cc5d99")
    ];

    public static string GetSilksongSaveBaseDir()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(home, "AppData", "LocalLow", "Team Cherry", "Hollow Knight Silksong");
        }

        // Unity's persistentDataPath on Linux; the Flatpak Steam's games keep theirs inside its own folder
        var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } xdg ? xdg : Path.Combine(home, ".config");
        var native = Path.Combine(config, "unity3d", "Team Cherry", "Hollow Knight Silksong");
        var flatpak = Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".config", "unity3d", "Team Cherry", "Hollow Knight Silksong");
        return !Directory.Exists(native) && Directory.Exists(flatpak) ? flatpak : native;
    }

    public static IReadOnlyList<string> DiscoverSettingsFiles(string? saveBaseDir = null)
    {
        var baseDir = saveBaseDir ?? GetSilksongSaveBaseDir();
        if (!Directory.Exists(baseDir)) return [];

        return Directory.GetDirectories(baseDir)
            .Select(dir => Path.Combine(dir, "ssmp", "modsettings.json"))
            .Where(File.Exists)
            .OrderByDescending(p => !Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(p)))!.Equals("default", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(File.GetLastWriteTimeUtc)
            .ToList();
    }

    public static string? PickPreferredSettingsPath(GameEdition edition, string? saveBaseDir = null)
    {
        var files = DiscoverSettingsFiles(saveBaseDir);
        if (files.Count == 0) return null;

        if (edition == GameEdition.GamePass)
        {
            var def = files.FirstOrDefault(p =>
                string.Equals(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(p))), "default", StringComparison.OrdinalIgnoreCase));
            if (def != null) return def;
        }
        else if (edition == GameEdition.Steam)
        {
            var steam = files.FirstOrDefault(p =>
                ulong.TryParse(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(p))), out _));
            if (steam != null) return steam;
        }

        return files[0];
    }

    public static PlayerProfileInfo Load(GameEdition edition, string? explicitPath = null, string? saveBaseDir = null)
    {
        var files = DiscoverSettingsFiles(saveBaseDir);
        var target = explicitPath ?? PickPreferredSettingsPath(edition, saveBaseDir);
        if (string.IsNullOrEmpty(target) || !File.Exists(target))
        {
            return new PlayerProfileInfo("", 0, target, files);
        }

        try
        {
            var node = JsonNode.Parse(File.ReadAllText(target)) as JsonObject;
            var name = node?["Username"]?.AsValue().TryGetValue<string>(out var u) == true ? u : "";
            var dress = node?["DressColor"]?.AsValue().TryGetValue<int>(out var d) == true ? d : 0;
            dress = Math.Clamp(dress, 0, DressColors.Count - 1);
            return new PlayerProfileInfo(name, dress, target, files);
        }
        catch
        {
            return new PlayerProfileInfo("", 0, target, files);
        }
    }

    public static string SanitizeUsername(string raw) =>
        new string(raw.Where(char.IsLetterOrDigit).Take(32).ToArray());

    public static void Save(string settingsPath, string username, int dressColor)
    {
        var cleanName = SanitizeUsername(username);
        var cleanDress = Math.Clamp(dressColor, 0, DressColors.Count - 1);

        JsonObject obj;
        if (File.Exists(settingsPath))
        {
            obj = JsonNode.Parse(File.ReadAllText(settingsPath)) as JsonObject ?? new JsonObject();
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            obj = new JsonObject();
        }

        obj["Username"] = cleanName;
        obj["DressColor"] = cleanDress;

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(settingsPath, obj.ToJsonString(options));
    }
}
