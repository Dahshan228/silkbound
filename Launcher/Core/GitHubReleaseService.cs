using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace SilkboundLauncher.Core;

/// <summary>
/// Queries GitHub Releases on <c>Dahshan228/silkbound</c> (with optional PAT while private) and downloads mod zips.
/// </summary>
internal static class GitHubReleaseService
{
    public static bool TryParseVersion(string? raw, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var cleaned = raw.Trim().TrimStart('v', 'V');
        var dash = cleaned.IndexOf('-');
        if (dash > 0) cleaned = cleaned[..dash];
        return Version.TryParse(cleaned, out version);
    }

    public static int CompareVersions(string? left, string? right)
    {
        var okL = TryParseVersion(left, out var vL);
        var okR = TryParseVersion(right, out var vR);
        if (okL && okR) return vL!.CompareTo(vR!);
        if (okL) return 1;
        if (okR) return -1;
        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<ReleaseInfo> ParseReleasesJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];

        var releases = new List<ReleaseInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("draft", out var draftProp) && draftProp.GetBoolean()) continue;

            var tag = item.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "" : "";
            var name = item.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? tag : tag;
            var body = item.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? "" : "";
            var prerelease = item.TryGetProperty("prerelease", out var preProp) && preProp.GetBoolean();
            DateTimeOffset? published = item.TryGetProperty("published_at", out var pubProp) &&
                                        DateTimeOffset.TryParse(pubProp.GetString(), out var dt)
                ? dt
                : null;

            ReleaseAssetInfo? pickedAsset = null, launcherAsset = null;
            var modZip = false;
            if (item.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    var assetName = asset.TryGetProperty("name", out var an) ? an.GetString() ?? "" : "";
                    var url = asset.TryGetProperty("browser_download_url", out var du) ? du.GetString() ?? "" : "";
                    var apiUrl = asset.TryGetProperty("url", out var au) ? au.GetString() ?? "" : "";
                    var size = asset.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0;
                    // GitHub's "sha256:<hex>" of the file
                    var digest = asset.TryGetProperty("digest", out var dg) && dg.GetString() is { } d &&
                                 d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                        ? d[7..].ToLowerInvariant()
                        : null;
                    var candidate = new ReleaseAssetInfo(assetName, string.IsNullOrEmpty(apiUrl) ? url : apiUrl, size, digest);

                    if (assetName.Equals(LauncherSelfUpdate.AssetName, StringComparison.OrdinalIgnoreCase))
                    {
                        launcherAsset = candidate;
                        continue;
                    }
                    if (modZip || !assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                    if (assetName.StartsWith("SSMP-source", StringComparison.OrdinalIgnoreCase)) continue;

                    if (assetName.StartsWith("SilksongCoop", StringComparison.OrdinalIgnoreCase) ||
                        assetName.StartsWith("Silkbound", StringComparison.OrdinalIgnoreCase))
                    {
                        pickedAsset = candidate;
                        modZip = true;
                        continue;
                    }
                    pickedAsset ??= candidate;
                }
            }

            if (pickedAsset == null) continue;
            var version = TryParseVersion(tag, out var parsed)
                ? parsed!.ToString()
                : tag.TrimStart('v', 'V');

            releases.Add(new ReleaseInfo(tag, version, name, published, body, prerelease, pickedAsset, launcherAsset));
        }

        return releases
            .OrderByDescending(r => TryParseVersion(r.Version, out var v) ? v : new Version(0, 0))
            .ThenByDescending(r => r.PublishedAt ?? DateTimeOffset.MinValue)
            .ToList();
    }

    public static async Task<(IReadOnlyList<ReleaseInfo> Releases, string? Error, bool AuthRequired)> FetchReleasesAsync(
        string repoSlug,
        string? token,
        CancellationToken ct = default)
    {
        using var client = CreateClient(token, acceptJson: true);
        var url = $"https://api.github.com/repos/{repoSlug.Trim().Trim('/')}/releases?per_page=15";
        try
        {
            using var resp = await client.GetAsync(url, ct);
            if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                var hint = string.IsNullOrWhiteSpace(token)
                    ? "Repository is private or unreachable without a GitHub token. Add a token in Versions or install from a local .zip."
                    : $"GitHub rejected request ({(int)resp.StatusCode} {resp.ReasonPhrase}). Check token permissions.";
                return ([], hint, true);
            }
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct);
            return (ParseReleasesJson(json), null, false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ([], $"Could not reach GitHub: {ex.Message}", false);
        }
    }

    public static async Task<string> DownloadAssetAsync(
        ReleaseAssetInfo asset,
        string? token,
        IProgress<ProgressReport>? progress = null,
        CancellationToken ct = default)
    {
        using var client = CreateClient(null, acceptJson: false);
        var cacheDir = Path.Combine(LauncherStateStore.AppDataDir, "downloads");
        Directory.CreateDirectory(cacheDir);
        var destPath = Path.Combine(cacheDir, asset.Name);
        var tempPath = destPath + ".part";

        using var request = DownloadRequest(asset, token);
        using var resp = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        var total = resp.Content.Headers.ContentLength ?? asset.SizeBytes;
        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(tempPath))
        {
            var buffer = new byte[81920];
            long received = 0;
            int read;
            while ((read = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                received += read;
                var pct = total > 0 ? Math.Min(100.0, received * 100.0 / total) : (double?)null;
                progress?.Report(new ProgressReport("downloading", $"Downloading {asset.Name}...", pct, received, total));
            }
        }

        File.Move(tempPath, destPath, overwrite: true);
        return destPath;
    }

    /// <summary>
    /// The request for an asset's file. Its API url answers with the asset's JSON details unless asked for the file
    /// (octet-stream), with or without a token; GitHub then redirects to the file.
    /// </summary>
    public static HttpRequestMessage DownloadRequest(ReleaseAssetInfo asset, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, asset.DownloadUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        }
        return request;
    }

    public static IReadOnlyList<string> FindLocalReleaseZips(string? startDirectory = null)
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = new[]
        {
            startDirectory ?? AppContext.BaseDirectory,
            Directory.GetCurrentDirectory(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "SilksongCoop", "release")
        };

        foreach (var root in roots)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            var dir = new DirectoryInfo(root);
            for (var depth = 0; depth < 4 && dir != null; depth++, dir = dir.Parent)
            {
                var rel = Path.Combine(dir.FullName, "release");
                foreach (var searchDir in new[] { dir.FullName, rel })
                {
                    if (!Directory.Exists(searchDir)) continue;
                    foreach (var file in Directory.GetFiles(searchDir, "*.zip"))
                    {
                        var name = Path.GetFileName(file);
                        if (name.StartsWith("SilksongCoop", StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith("Silkbound", StringComparison.OrdinalIgnoreCase))
                        {
                            candidates.Add(Path.GetFullPath(file));
                        }
                    }
                }
            }
        }

        return candidates.OrderByDescending(File.GetLastWriteTimeUtc).ToList();
    }

    private static HttpClient CreateClient(string? token, bool acceptJson)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SilkboundLauncher");
        if (acceptJson)
        {
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }
        if (!string.IsNullOrWhiteSpace(token))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        }
        return client;
    }
}
