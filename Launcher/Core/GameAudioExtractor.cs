using System.IO;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using Fmod5Sharp;
using NVorbis;

namespace SilkboundLauncher.Core;

/// <summary>
/// Extracts Hollow Knight: Silksong's UI menu AudioClips directly from the user's local game bundles
/// at runtime into <c>%LOCALAPPDATA%\Silkbound\audio-cache\*.wav</c> (no game audio is bundled in the repo).
/// Clip mappings match Silksong's <c>MenuAudioController</c> (<c>UIManager.uiAudioPlayer</c>):
/// <c>ui_change_selection_fast</c> (select/slider), <c>ui_button_confirm</c> (submit),
/// and <c>ui_button_cancel</c> (cancel).
/// </summary>
internal static class GameAudioExtractor
{
    public static string DefaultCacheDir => Path.Combine(LauncherStateStore.AppDataDir, "audio-cache");

    private static readonly (string Role, string[] ClipPreferences)[] RoleClipMap =
    [
        ("select", ["ui_change_selection_fast", "ui_change_selection"]),
        ("slider", ["ui_change_selection_fast", "ui_option_click", "ui_change_selection"]),
        ("submit", ["ui_button_confirm"]),
        ("cancel", ["ui_button_cancel"])
    ];

    private static readonly string[] UiAudioBundleNames =
    [
        "sfxstaticpatch_assets_ui.bundle",
        "sfxstatic_assets_ui.bundle"
    ];

    public static IReadOnlyDictionary<string, string> GetCachedAudioFiles(string? cacheDir = null)
    {
        var dir = cacheDir ?? DefaultCacheDir;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(dir)) return map;

        foreach (var (role, _) in RoleClipMap)
        {
            var file = Path.Combine(dir, role + ".wav");
            if (File.Exists(file) && new FileInfo(file).Length > 44)
            {
                map[role] = file;
            }
        }
        return map;
    }

    public static (byte[] AudioBytes, string Extension)? DecodeFsb5Sample(byte[] fsbBytes)
    {
        if (fsbBytes.Length == 0) return null;
        if (!FsbLoader.TryLoadFsbFromByteArray(fsbBytes, out var bank) || bank == null || bank.Samples.Count == 0)
        {
            return null;
        }
        if (bank.Samples[0].RebuildAsStandardFileFormat(out var outBytes, out var ext) &&
            outBytes != null && outBytes.Length > 0 && !string.IsNullOrWhiteSpace(ext))
        {
            return (outBytes, ext.TrimStart('.').ToLowerInvariant());
        }
        return null;
    }

    public static byte[]? DecodeOggToWav(byte[] oggBytes)
    {
        if (oggBytes.Length == 0) return null;
        using var ms = new MemoryStream(oggBytes, writable: false);
        using var vorbis = new VorbisReader(ms, closeOnDispose: false);
        if (vorbis.Channels <= 0 || vorbis.SampleRate <= 0) return null;

        var chunk = new float[4096 * vorbis.Channels];
        using var pcmOut = new MemoryStream();
        using var bw = new BinaryWriter(pcmOut);

        // Placeholder 44-byte RIFF/WAVE header filled after reading all Vorbis frames.
        bw.Write(new byte[44]);

        long sampleCount = 0;
        int read;
        while ((read = vorbis.ReadSamples(chunk, 0, chunk.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var clamped = Math.Clamp(chunk[i], -1f, 1f);
                var sample16 = (short)Math.Round(clamped * short.MaxValue);
                bw.Write(sample16);
            }
            sampleCount += read;
        }

        if (sampleCount == 0) return null;

        var dataBytes = checked((int)(sampleCount * sizeof(short)));
        var byteRate = vorbis.SampleRate * vorbis.Channels * sizeof(short);
        var blockAlign = (short)(vorbis.Channels * sizeof(short));

        pcmOut.Position = 0;
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16); // PCM fmt chunk size
        bw.Write((short)1); // IEEE/Linear PCM
        bw.Write((short)vorbis.Channels);
        bw.Write(vorbis.SampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);
        bw.Flush();

        return pcmOut.ToArray();
    }

    public static IReadOnlyDictionary<string, string> EnsureExtracted(
        IEnumerable<string> gameRootDirs,
        string? cacheDir = null)
    {
        var dir = cacheDir ?? DefaultCacheDir;
        var existing = GetCachedAudioFiles(dir);
        if (existing.Count >= RoleClipMap.Length)
        {
            return existing;
        }

        var wantedClipNames = new HashSet<string>(
            RoleClipMap.SelectMany(r => r.ClipPreferences),
            StringComparer.OrdinalIgnoreCase);

        var decodedWavByClipName = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        foreach (var gameRoot in gameRootDirs.Where(d => !string.IsNullOrWhiteSpace(d)))
        {
            var aaDir = Path.Combine(gameRoot, "Hollow Knight Silksong_Data", "StreamingAssets", "aa",
                OperatingSystem.IsWindows() ? "StandaloneWindows64" : "StandaloneLinux64");
            if (!Directory.Exists(aaDir)) continue;

            foreach (var bundleName in UiAudioBundleNames)
            {
                var bundlePath = Path.Combine(aaDir, bundleName);
                if (!File.Exists(bundlePath)) continue;

                try
                {
                    ExtractWantedClipsFromBundle(bundlePath, wantedClipNames, decodedWavByClipName);
                }
                catch
                {
                    // Ignore unreadable bundle; no synthetic fallback beeps are played.
                }

                if (AllRolesSatisfied(decodedWavByClipName)) break;
            }

            if (AllRolesSatisfied(decodedWavByClipName)) break;
        }

        if (decodedWavByClipName.Count > 0)
        {
            Directory.CreateDirectory(dir);
            foreach (var (role, prefs) in RoleClipMap)
            {
                if (existing.ContainsKey(role)) continue;
                var match = prefs.FirstOrDefault(decodedWavByClipName.ContainsKey);
                if (match == null) continue;

                var wavBytes = decodedWavByClipName[match];
                var destPath = Path.Combine(dir, $"{role}.wav");
                var tempPath = destPath + ".part";
                File.WriteAllBytes(tempPath, wavBytes);
                File.Move(tempPath, destPath, overwrite: true);
            }
        }

        return GetCachedAudioFiles(dir);
    }

    private static bool AllRolesSatisfied(IReadOnlyDictionary<string, byte[]> decoded) =>
        RoleClipMap.All(r => r.ClipPreferences.Any(decoded.ContainsKey));

    private static void ExtractWantedClipsFromBundle(
        string bundlePath,
        HashSet<string> wantedNames,
        Dictionary<string, byte[]> output)
    {
        var manager = new AssetsManager();
        var bun = manager.LoadBundleFile(bundlePath, unpackIfPacked: true);
        try
        {
            var dirs = bun.file.BlockAndDirInfo.DirectoryInfos;
            for (var fi = 0; fi < dirs.Count; fi++)
            {
                var entryName = dirs[fi].Name;
                if (entryName.EndsWith(".resS", StringComparison.OrdinalIgnoreCase) ||
                    entryName.EndsWith(".resource", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var aInst = manager.LoadAssetsFileFromBundle(bun, fi, false);
                foreach (var info in aInst.file.AssetInfos)
                {
                    if (info.TypeId != (int)AssetClassID.AudioClip) continue;
                    var bf = manager.GetBaseField(aInst, info);
                    if (bf == null) continue;

                    var clipName = bf["m_Name"].AsString;
                    if (!wantedNames.Contains(clipName) || output.ContainsKey(clipName)) continue;

                    var fsbBytes = ReadAudioClipPayload(bun, bf);
                    if (fsbBytes == null) continue;

                    var decoded = DecodeFsb5Sample(fsbBytes);
                    if (decoded == null) continue;

                    byte[]? wavBytes = decoded.Value.Extension switch
                    {
                        "wav" => decoded.Value.AudioBytes,
                        "ogg" => DecodeOggToWav(decoded.Value.AudioBytes),
                        _ => null
                    };

                    if (wavBytes != null && wavBytes.Length > 44)
                    {
                        output[clipName] = wavBytes;
                    }
                }
            }
        }
        finally
        {
            manager.UnloadAll(true);
        }
    }

    private static byte[]? ReadAudioClipPayload(BundleFileInstance bun, AssetTypeValueField clipField)
    {
        var resField = clipField["m_Resource"];
        if (!resField.IsDummy)
        {
            var size = resField["m_Size"].AsLong;
            if (size > 0 && size <= int.MaxValue)
            {
                var offset = resField["m_Offset"].AsLong;
                var source = resField["m_Source"].AsString;
                var resEntryName = Path.GetFileName(source);
                var dirs = bun.file.BlockAndDirInfo.DirectoryInfos;
                var resDir = dirs.FirstOrDefault(d => d.Name.Equals(resEntryName, StringComparison.OrdinalIgnoreCase));
                if (resDir != null)
                {
                    var reader = bun.file.DataReader;
                    reader.Position = resDir.Offset + offset;
                    return reader.ReadBytes((int)size);
                }
            }
        }

        var inlineField = clipField["m_AudioData"];
        if (!inlineField.IsDummy)
        {
            var bytes = inlineField.AsByteArray;
            if (bytes != null && bytes.Length > 0) return bytes;
        }

        return null;
    }
}
