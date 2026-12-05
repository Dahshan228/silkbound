namespace SilkboundLauncher.Core;

internal sealed record PatchNoteEntry(
    string Version,
    string Title,
    string Summary,
    string[] Highlights,
    string Source = "Built-in"
);

/// <summary>
/// Built-in Silkbound release highlights merged with live GitHub Releases notes when available.
/// </summary>
internal static class PatchNotesCatalog
{
    public static readonly IReadOnlyList<PatchNoteEntry> BuiltIn =
    [
        new("0.3.29", "Hosting & Controller Fixes", "2026-12-01",
        [
            "Controller and keyboard can now pick save slots after selecting Host a Game.",
            "Backing out of save slots returns cleanly to Host a Game instead of the title menu.",
            "Cancelling out of save slots closes the pending matchmaking lobby and frees port 26960."
        ]),
        new("0.3.28", "Silksong-Style Multiplayer Menu", "2026-11-27",
        [
            "Rebuilt every screen after Start Multiplayer from Silksong's own menu screens, cursors, and fades.",
            "Added copyable Invite Code row in the Waiting Room and unified Public Games browser.",
            "Fixed SSMP fallback panel scaling across 960p, 1080p, 1440p, and ultrawide windows."
        ]),
        new("0.3.27", "World Sync, Grand Mother Silk & Black-Threaded Enemies", "2026-11-27",
        [
            "Black-threaded enemy rolls and void attacks now sync from the scene host and target the nearest player.",
            "Grand Mother Silk, Lost Lace, Abyss Mass, and Bell Eater scale for co-op and play identically on all screens.",
            "World coin breaks, dust storms, windy clips, Tormented Trobbio death/flares, and revived enemies all sync."
        ]),
        new("0.3.26", "Act 3 & Boss Sync Polish", "2026-11-25",
        [
            "Fixed Act 3 entry disconnect and enabled independent waking binds.",
            "Fixed Coral Drillers damage forwarding, phase scaling, and post-win arena gates.",
            "Synced initial room-scripted boss health baselines (Cogwork Dancers)."
        ])
    ];

    public static string[] ParseGitHubHighlights(string? markdownBody, int maxItems = 6)
    {
        if (string.IsNullOrWhiteSpace(markdownBody)) return [];
        var bullets = new List<string>();
        var fallbackLines = new List<string>();

        foreach (var raw in markdownBody.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.StartsWith('#')) continue;
            if (line.StartsWith("- ") || line.StartsWith("* "))
            {
                var cleaned = StripMarkdownFormatting(line[2..]);
                if (!string.IsNullOrWhiteSpace(cleaned)) bullets.Add(cleaned);
            }
            else if (!line.StartsWith("```"))
            {
                var cleaned = StripMarkdownFormatting(line);
                if (!string.IsNullOrWhiteSpace(cleaned)) fallbackLines.Add(cleaned);
            }
        }

        var picked = bullets.Count > 0 ? bullets : fallbackLines;
        return picked.Take(maxItems).ToArray();
    }

    public static IReadOnlyList<PatchNoteEntry> MergeWithGitHubReleases(IReadOnlyList<ReleaseInfo> releases)
    {
        var map = new Dictionary<string, PatchNoteEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in BuiltIn)
        {
            map[entry.Version] = entry;
        }

        foreach (var rel in releases)
        {
            var highlights = ParseGitHubHighlights(rel.Body);
            if (highlights.Length == 0 && map.TryGetValue(rel.Version, out var existing))
            {
                highlights = existing.Highlights;
            }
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
