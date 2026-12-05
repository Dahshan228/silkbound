namespace SilkboundLauncher.Core;

internal sealed record PatchNoteEntry(
    string Version,
    string Title,
    string Summary,
    string[] Highlights,
    string Source = "Built-in"
);

/// <summary>
/// The patch notes of the GitHub releases.
/// </summary>
internal static class PatchNotesCatalog
{
    public static string[] ParseGitHubHighlights(string? markdownBody, int maxItems = 6)
    {
        if (string.IsNullOrWhiteSpace(markdownBody)) return [];
        var bullets = new List<string>();
        var fallbackLines = new List<string>();
        var inBullet = false;

        foreach (var raw in markdownBody.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                inBullet = false;
            }
            else if (line.StartsWith("- ") || line.StartsWith("* "))
            {
                bullets.Add(line[2..]);
                inBullet = true;
            }
            else if (inBullet)
            {
                // a wrapped bullet: the line right under it is still that bullet
                bullets[^1] += " " + line;
            }
            else if (!line.StartsWith("```"))
            {
                fallbackLines.Add(line);
            }
        }

        var picked = bullets.Count > 0 ? bullets : fallbackLines;
        return picked.Select(StripMarkdownFormatting).Where(s => !string.IsNullOrWhiteSpace(s)).Take(maxItems).ToArray();
    }

    public static IReadOnlyList<PatchNoteEntry> MergeWithGitHubReleases(IReadOnlyList<ReleaseInfo> releases)
    {
        var map = new Dictionary<string, PatchNoteEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var rel in releases)
        {
            var highlights = ParseGitHubHighlights(rel.Body);
            if (highlights.Length == 0)
            {
                highlights = [$"Release archive {rel.ZipAsset.Name} available on GitHub."];
            }

            var dateText = rel.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "GitHub Release";
            var title = string.IsNullOrWhiteSpace(rel.Name) ? $"Silkbound {rel.Version}" : rel.Name;
            map[rel.Version] = new PatchNoteEntry(rel.Version, title, dateText, highlights, "GitHub");
        }

        return map.Values
            .OrderByDescending(n => GitHubReleaseService.TryParseVersion(n.Version, out var v) ? v : new Version(0, 0))
            .ToList();
    }

    private static string StripMarkdownFormatting(string text) =>
        text.Replace("**", "").Replace("`", "").Trim();
}
