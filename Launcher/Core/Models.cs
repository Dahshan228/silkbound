using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Launcher.Tests")]

namespace SilkboundLauncher.Core;

internal enum GameEdition
{
    Steam,
    GamePass,
    Custom
}

internal enum ModInstallKind
{
    Vanilla,
    Isolated,
    Legacy,
    TestMode
}

internal sealed record DetectedGameInstall
{
    public required string Id { get; init; }
    public required GameEdition Edition { get; init; }
    public required string DisplayName { get; init; }
    public required string RootPath { get; init; }
    public required string ExecutablePath { get; init; }
    public string? BuildId { get; init; }
    public ModInstallKind InstallKind { get; init; }
    public string? InstalledVersion { get; init; }
    public bool IsTestMode { get; init; }
    public bool HasLegacyBepInEx { get; init; }
    public bool DoorstopEnabledByDefault { get; init; }
    public string? PackageFamilyName { get; init; }
    public string? PackageAppId { get; init; }
    public string? LogPath { get; init; }
    public string? MarksPath { get; init; }
    public bool IsRunning { get; init; }
}

internal sealed record ReleaseAssetInfo(
    string Name,
    string DownloadUrl,
    long SizeBytes,
    string? Sha256 = null
);

internal sealed record ReleaseInfo(
    string TagName,
    string Version,
    string Name,
    DateTimeOffset? PublishedAt,
    string Body,
    bool IsPrerelease,
    ReleaseAssetInfo ZipAsset,
    ReleaseAssetInfo? LauncherAsset = null
);

internal sealed class LauncherState
{
    public string? SelectedInstallId { get; set; }
    public string? CustomGamePath { get; set; }
    public string GitHubRepo { get; set; } = "Dahshan228/silkbound";
    public string? ProtectedGitHubToken { get; set; }
    public bool SoundEnabled { get; set; } = true;
    public bool EmbersEnabled { get; set; } = true;
    public string? RecentLocalZipPath { get; set; }
}

internal sealed record DressColorOption(int Index, string Name, string HexPreview);

internal sealed record PlayerProfileInfo(
    string Username,
    int DressColor,
    string? SettingsPath,
    IReadOnlyList<string> AvailableSettingsPaths
);

internal sealed record ProgressReport(
    string Stage,
    string Message,
    double? Percent = null,
    long BytesReceived = 0,
    long TotalBytes = 0
);
