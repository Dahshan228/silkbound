using System.IO;
using System.Security.Cryptography;

namespace SilkboundLauncher.Core;

/// <summary>
/// The launcher keeps itself current. When the newest release that carries a launcher carries a different file from the
/// one running (GitHub's sha256 digest of it), that file is downloaded, checked against the digest and swapped in.
/// An unchanged launcher attached to a release again has the same digest, so it is never downloaded twice.
/// </summary>
internal static class LauncherSelfUpdate
{
    public static readonly string AssetName = OperatingSystem.IsWindows() ? "SilkboundLauncher.exe" : "SilkboundLauncher-linux-x64";

    public static ReleaseAssetInfo? Pick(IEnumerable<ReleaseInfo> releases, string ownSha256)
    {
        var launcher = releases.FirstOrDefault(r => r.LauncherAsset != null)?.LauncherAsset;
        return launcher?.Sha256 is { } sha && !sha.Equals(ownSha256, StringComparison.OrdinalIgnoreCase) ? launcher : null;
    }

    public static string Sha256Of(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    /// <summary>A launcher built in the source tree (its project file in a folder above) is the developer's.</summary>
    public static bool IsDevBuild(string exePath)
    {
        for (var dir = Path.GetDirectoryName(exePath); dir != null; dir = Path.GetDirectoryName(dir))
        {
            if (Directory.EnumerateFiles(dir, "SilkboundLauncher*.csproj").Any()) return true;   // the Windows or Linux one
        }
        return false;
    }

    public static void Install(string downloaded, ReleaseAssetInfo asset, string exePath)
    {
        if (!string.Equals(Sha256Of(downloaded), asset.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(downloaded);
            throw new InvalidDataException("the downloaded launcher is not the release's file. Try again later.");
        }
        Swap(downloaded, exePath);
    }

    /// <summary>A running exe can be renamed but not replaced: it steps aside as .old, removed at the next start.</summary>
    public static void Swap(string newExe, string exePath)
    {
        // a download never comes with Linux's run permission (rwxr-xr-x)
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(newExe, (UnixFileMode) 0b111_101_101);
        var old = exePath + ".old";
        File.Delete(old);
        File.Move(exePath, old);
        try
        {
            File.Move(newExe, exePath);
        }
        catch
        {
            File.Move(old, exePath);
            throw;
        }
    }

    public static void CleanUp(string exePath)
    {
        try
        {
            File.Delete(exePath + ".old");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // still held by the closing launcher: the next start removes it
        }
    }
}
