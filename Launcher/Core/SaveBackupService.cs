using System.IO;
using System.IO.Compression;

namespace SilkboundLauncher.Core;

internal sealed record SaveBackupResult(
    string ZipPath,
    int FileCount,
    long SizeBytes,
    DateTimeOffset CreatedAt
);

/// <summary>
/// Creates timestamped zip backups of the player's Silksong save directory before updates or co-op sessions.
/// </summary>
internal static class SaveBackupService
{
    // .NET's MyDocuments is the home folder itself on Linux: ~/Documents there, when it exists
    public static string DefaultBackupDir => Path.Combine(
        OperatingSystem.IsWindows() || !Directory.Exists(LinuxDocuments)
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            : LinuxDocuments,
        "Silkbound Backups");

    private static string LinuxDocuments =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");

    public static SaveBackupResult CreateBackup(string? sourceSaveDir = null, string? destinationDir = null)
    {
        var srcDir = Path.GetFullPath(sourceSaveDir ?? ProfileSettingsService.GetSilksongSaveBaseDir());
        if (!Directory.Exists(srcDir))
        {
            throw new DirectoryNotFoundException($"Silksong save directory not found: {srcDir}");
        }

        var files = Directory.GetFiles(srcDir, "*", SearchOption.AllDirectories)
            .Where(f => !ShouldSkipFile(f))
            .ToList();
        if (files.Count == 0)
        {
            throw new InvalidOperationException("No save files found to back up.");
        }

        var outDir = Path.GetFullPath(destinationDir ?? DefaultBackupDir);
        Directory.CreateDirectory(outDir);

        var now = DateTimeOffset.Now;
        var zipPath = Path.Combine(outDir, $"Silksong-Saves-{now:yyyyMMdd-HHmmss}.zip");
        var tempPath = zipPath + ".part";
        if (File.Exists(tempPath)) File.Delete(tempPath);

        try
        {
            using (var archive = ZipFile.Open(tempPath, ZipArchiveMode.Create))
            {
                foreach (var file in files)
                {
                    var rel = Path.GetRelativePath(srcDir, file).Replace('\\', '/');
                    var entry = archive.CreateEntry(rel, CompressionLevel.Optimal);
                    using var entryStream = entry.Open();
                    using var srcStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    srcStream.CopyTo(entryStream);
                }
            }

            File.Move(tempPath, zipPath, overwrite: true);
            var len = new FileInfo(zipPath).Length;
            return new SaveBackupResult(zipPath, files.Count, len, now);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    public static SaveBackupResult? GetLatestBackup(string? backupDir = null)
    {
        var dir = backupDir ?? DefaultBackupDir;
        if (!Directory.Exists(dir)) return null;

        var newest = Directory.GetFiles(dir, "Silksong-Saves-*.zip")
            .Select(p => new FileInfo(p))
            .OrderByDescending(fi => fi.LastWriteTimeUtc)
            .FirstOrDefault();

        return newest == null ? null : new SaveBackupResult(newest.FullName, 0, newest.Length, newest.LastWriteTime);
    }

    private static bool ShouldSkipFile(string path)
    {
        var name = Path.GetFileName(path);
        return name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ||
               name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
    }
}
