using System.Collections.Concurrent;
using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SilkboundLauncher.Bridge;

/// <summary>
/// Polyphonic, low-latency Windows audio playback engine for extracted Silksong menu WAV clips.
/// Normalizes all cached clips to 48kHz stereo float samples in memory so hover/click sounds
/// overlap cleanly without WebView2 AudioContext policies or synthetic fallback beeps.
/// </summary>
internal sealed class LauncherAudioPlayer : IDisposable
{
    private static readonly WaveFormat MixerFormat = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);

    private readonly object _gate = new();
    private readonly ConcurrentDictionary<string, float[]> _clips = new(StringComparer.OrdinalIgnoreCase);
    private WaveOutEvent? _output;
    private MixingSampleProvider? _mixer;
    private bool _disposed;

    public IReadOnlyCollection<string> LoadedRoles => _clips.Keys.ToArray();

    public void LoadClips(IReadOnlyDictionary<string, string> roleToWavPath)
    {
        foreach (var (role, path) in roleToWavPath)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
            try
            {
                var samples = ReadNormalizedStereoSamples(path);
                if (samples.Length > 0)
                {
                    _clips[role] = samples;
                }
            }
            catch
            {
                // Ignore corrupted cache entry.
            }
        }

        if (_clips.Count > 0)
        {
            EnsureMixerStarted();
        }
    }

    private static float GetRoleGain(string role) => role.ToLowerInvariant() switch
    {
        "select" or "slider" => 0.50f,
        "submit" or "cancel" => 0.34f,
        _ => 0.40f
    };

    public bool Play(string role)
    {
        if (_disposed || !_clips.TryGetValue(role, out var samples)) return false;

        var gain = GetRoleGain(role);
        lock (_gate)
        {
            if (_disposed) return false;
            EnsureMixerStartedLocked();
            _mixer?.AddMixerInput(new CachedClipSampleProvider(samples, MixerFormat, gain));
            return _mixer != null;
        }
    }

    private void EnsureMixerStarted()
    {
        lock (_gate)
        {
            EnsureMixerStartedLocked();
        }
    }

    private void EnsureMixerStartedLocked()
    {
        if (_disposed || _output != null) return;
        try
        {
            var mixer = new MixingSampleProvider(MixerFormat) { ReadFully = true };
            var output = new WaveOutEvent { DesiredLatency = 60, NumberOfBuffers = 3 };
            output.Init(mixer);
            output.Play();
            _mixer = mixer;
            _output = output;
        }
        catch
        {
            _mixer = null;
            _output?.Dispose();
            _output = null;
        }
    }

    private static float[] ReadNormalizedStereoSamples(string wavPath)
    {
        using var reader = new WaveFileReader(wavPath);
        ISampleProvider provider = reader.ToSampleProvider();

        if (provider.WaveFormat.Channels == 1)
        {
            provider = new MonoToStereoSampleProvider(provider);
        }
        else if (provider.WaveFormat.Channels > 2)
        {
            var mux = new MultiplexingSampleProvider([provider], 2);
            mux.ConnectInputToOutput(0, 0);
            mux.ConnectInputToOutput(1, 1);
            provider = mux;
        }

        if (provider.WaveFormat.SampleRate != MixerFormat.SampleRate)
        {
            provider = new WdlResamplingSampleProvider(provider, MixerFormat.SampleRate);
        }

        var list = new List<float>();
        var buffer = new float[4096];
        int read;
        while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++) list.Add(buffer[i]);
        }
        return [.. list];
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            try { _output?.Stop(); } catch { }
            _output?.Dispose();
            _output = null;
            _mixer = null;
        }
    }

    private sealed class CachedClipSampleProvider(float[] samples, WaveFormat waveFormat, float gain) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat { get; } = waveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            var available = samples.Length - _position;
            if (available <= 0) return 0;
            var toCopy = Math.Min(available, count);
            for (var i = 0; i < toCopy; i++)
            {
                buffer[offset + i] = samples[_position + i] * gain;
            }
            _position += toCopy;
            return toCopy;
        }
    }
}
