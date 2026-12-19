using System.IO;
using System.Reflection;

namespace SilkboundLauncher.Core;

/// <summary>
/// The launcher page's files (wwwroot), embedded in the launcher: the Windows window and the Linux server serve the same
/// ones. A resource is found by its name's end, so the projects' root namespaces don't matter.
/// </summary>
internal static class WebAssets
{
    public static (Stream? Stream, string ContentType) Open(string relativePath)
    {
        var rel = string.IsNullOrWhiteSpace(relativePath) ? "index.html" : relativePath.TrimStart('/');
        var asm = Assembly.GetExecutingAssembly();
        var dotted = rel.Replace('/', '.');
        // MSBuild names a resource in a folder with '-' as '_' (folder parts only), so both spellings are tried
        var name = asm.GetManifestResourceNames().FirstOrDefault(n =>
            n.EndsWith(".wwwroot." + dotted, StringComparison.OrdinalIgnoreCase) ||
            n.EndsWith(".wwwroot." + dotted.Replace('-', '_'), StringComparison.OrdinalIgnoreCase));
        return (name == null ? null : asm.GetManifestResourceStream(name), ContentType(rel));
    }

    public static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" => "text/html; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".js" => "application/javascript; charset=utf-8",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        ".ttf" => "font/ttf",
        ".woff2" => "font/woff2",
        ".ogg" => "audio/ogg",
        ".wav" => "audio/wav",
        ".txt" => "text/plain; charset=utf-8",
        _ => "application/octet-stream"
    };
}
