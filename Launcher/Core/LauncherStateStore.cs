using System.IO;
using System.Text.Json;

namespace SilkboundLauncher.Core;

internal static class LauncherStateStore
{
    public static string AppDataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Silkbound");

    public static string StatePath => Path.Combine(AppDataDir, "launcher.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static LauncherState Load()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                return JsonSerializer.Deserialize<LauncherState>(File.ReadAllText(StatePath)) ?? new LauncherState();
            }
        }
        catch
        {
            // Fall back to fresh defaults on corrupt state file.
        }
        return new LauncherState();
    }

    public static void Save(LauncherState state)
    {
        Directory.CreateDirectory(AppDataDir);
        File.WriteAllText(StatePath, JsonSerializer.Serialize(state, JsonOptions));
        // Linux: the file can hold the GitHub token (DpapiSecretStore), so only the user reads it (rw-------)
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(StatePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
