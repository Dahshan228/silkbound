using System.Text;

namespace SilkboundLauncher.Core;

/// <summary>
/// Parses and writes Unity Doorstop 4.x configuration files while preserving unrelated settings.
/// Keeps <c>enabled = false</c> on disk so direct Steam/Xbox launches stay pure vanilla.
/// </summary>
internal static class DoorstopConfig
{
    public const string DefaultTargetAssembly = @"Silkbound\BepInEx\core\BepInEx.Preloader.dll";

    public static bool ReadEnabled(string? content)
    {
        var value = ReadGeneralValue(content, "enabled");
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public static string? ReadTargetAssembly(string? content) =>
        ReadGeneralValue(content, "target_assembly");

    public static string BuildIsolatedConfig(
        string? existingContent,
        string targetAssembly = DefaultTargetAssembly,
        bool enabled = false)
    {
        if (string.IsNullOrWhiteSpace(existingContent))
        {
            return string.Join(Environment.NewLine, new[]
            {
                "# Managed by Silkbound Launcher (direct launches stay vanilla; launcher passes --doorstop-enabled true)",
                "[General]",
                $"enabled = {(enabled ? "true" : "false")}",
                $"target_assembly = {targetAssembly}",
                "redirect_output_log = false",
                "boot_config_override =",
                "ignore_disable_switch = false",
                "",
                "[UnityMono]",
                "dll_search_path_override =",
                "debug_enabled = false",
                "debug_address = 127.0.0.1:10000",
                "debug_suspend = false",
                ""
            });
        }

        return UpsertGeneralKeys(
            existingContent,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["enabled"] = enabled ? "true" : "false",
                ["target_assembly"] = targetAssembly,
                ["ignore_disable_switch"] = "false"
            });
    }

    public static string WithEnabled(string existingContent, bool enabled) =>
        UpsertGeneralKeys(
            existingContent,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["enabled"] = enabled ? "true" : "false"
            });

    private static string? ReadGeneralValue(string? content, string key)
    {
        if (string.IsNullOrEmpty(content)) return null;
        var inGeneral = false;
        foreach (var rawLine in content.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inGeneral = string.Equals(line[1..^1].Trim(), "General", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inGeneral) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var k = line[..eq].Trim();
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
            {
                return line[(eq + 1)..].Trim();
            }
        }
        return null;
    }

    private static string UpsertGeneralKeys(string existingContent, IReadOnlyDictionary<string, string> updates)
    {
        var lines = existingContent.Replace("\r\n", "\n").Split('\n').ToList();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var inGeneral = false;
        var foundGeneral = false;
        var generalInsertIndex = lines.Count;

        for (var i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                if (inGeneral)
                {
                    generalInsertIndex = i;
                }
                inGeneral = string.Equals(trimmed[1..^1].Trim(), "General", StringComparison.OrdinalIgnoreCase);
                if (inGeneral)
                {
                    foundGeneral = true;
                    generalInsertIndex = i + 1;
                }
                continue;
            }

            if (!inGeneral || trimmed.Length == 0 || trimmed.StartsWith('#') || trimmed.StartsWith(';'))
            {
                continue;
            }

            var eq = trimmed.IndexOf('=');
            if (eq <= 0) continue;
            var key = trimmed[..eq].Trim();
            if (updates.TryGetValue(key, out var newVal))
            {
                lines[i] = $"{key} = {newVal}";
                seen.Add(key);
                generalInsertIndex = i + 1;
            }
        }

        if (!foundGeneral)
        {
            var prefix = new List<string> { "[General]" };
            foreach (var kv in updates)
            {
                prefix.Add($"{kv.Key} = {kv.Value}");
            }
            prefix.Add("");
            lines.InsertRange(0, prefix);
        }
        else
        {
            var missing = updates.Where(kv => !seen.Contains(kv.Key)).Select(kv => $"{kv.Key} = {kv.Value}").ToList();
            if (missing.Count > 0)
            {
                lines.InsertRange(generalInsertIndex, missing);
            }
        }

        var result = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            result.Append(lines[i]);
            if (i < lines.Count - 1) result.Append(Environment.NewLine);
        }
        return result.ToString();
    }
}
