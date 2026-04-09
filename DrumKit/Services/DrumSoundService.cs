#if IOS || MACCATALYST
using AVFoundation;
using Foundation;

namespace DrumKit.Services;

/// <summary>
/// Drum sound service that synthesises PCM audio at startup and plays each
/// hit via <see cref="AVAudioPlayer"/>.  No external audio files are required.
///
/// Works on both iOS (iPhone / iPad) and macOS (Mac Catalyst) because both
/// platforms share the AVFoundation framework.
/// </summary>
public sealed class DrumSoundService : IDrumSoundService, IDisposable
{
    // Pre-generated WAV bytes keyed by drum name (lower-case).
    private readonly Dictionary<string, byte[]> _sounds;

    // Players that are currently playing are kept alive here until finished.
    private readonly List<AVAudioPlayer> _activePlayers = [];
    private readonly object _lock = new();

    public DrumSoundService()
    {
        // Configure the audio session once so playback works in silent mode.
        var session = AVAudioSession.SharedInstance();
        session.SetCategory(AVAudioSessionCategory.Playback, out _);
        session.SetActive(true, out _);

        // Pre-generate all sounds at startup to avoid latency on first tap.
        _sounds = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["kick"]         = Synthesize(DrumType.Kick,    80.0,  0.50),
            ["snare"]        = Synthesize(DrumType.Snare,  200.0,  0.25),
            ["hihat_closed"] = Synthesize(DrumType.HiHat, 8000.0,  0.08),
            ["hihat_open"]   = Synthesize(DrumType.HiHat, 6000.0,  0.35),
            ["tom1"]         = Synthesize(DrumType.Tom,    160.0,  0.30),
            ["tom2"]         = Synthesize(DrumType.Tom,    120.0,  0.35),
            ["floor_tom"]    = Synthesize(DrumType.Tom,     90.0,  0.40),
            ["crash"]        = Synthesize(DrumType.Cymbal, 5000.0, 0.80),
            ["ride"]         = Synthesize(DrumType.Cymbal, 4000.0, 0.60),
        };
    }

    /// <inheritdoc/>
    public void Play(string drumName)
    {
        if (!_sounds.TryGetValue(drumName, out var wav)) return;

        // Schedule playback on a background thread to keep the UI responsive.
        Task.Run(() =>
        {
            var data   = NSData.FromArray(wav);
            var player = new AVAudioPlayer(data, out NSError? error);
            if (player is null || error is not null) return;

            player.FinishedPlaying += OnFinished;

            lock (_lock)
            {
                _activePlayers.Add(player);
            }

            player.Play();
        });
    }

    private void OnFinished(object? sender, AVStatusEventArgs _)
    {
        if (sender is not AVAudioPlayer player) return;
        player.FinishedPlaying -= OnFinished;
        lock (_lock)
        {
            _activePlayers.Remove(player);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var p in _activePlayers)
            {
                p.Stop();
                p.Dispose();
            }
            _activePlayers.Clear();
        }
    }

    // ── PCM Synthesis ────────────────────────────────────────────────────────

    private enum DrumType { Kick, Snare, HiHat, Tom, Cymbal }

    /// <summary>
    /// Returns a 44-byte WAV header + 16-bit mono PCM data for the requested drum.
    /// </summary>
    private static byte[] Synthesize(DrumType type, double frequency, double duration,
                                     int sampleRate = 44100)
    {
        int      numSamples = (int)(sampleRate * duration);
        var      pcm        = new byte[numSamples * 2];   // 16-bit LE mono
        var      rng        = new Random(42);              // fixed seed → deterministic

        for (int i = 0; i < numSamples; i++)
        {
            double t        = (double)i / sampleRate;
            double envelope = Math.Exp(-t / duration * 5.0);   // smooth exponential decay
            double sample   = Shape(type, t, frequency, envelope, rng);

            sample = Math.Clamp(sample, -1.0, 1.0);
            short s16 = (short)(sample * 32_767);
            pcm[i * 2]     = (byte)(s16 & 0xFF);
            pcm[i * 2 + 1] = (byte)(s16 >> 8 & 0xFF);
        }

        return WrapInWav(pcm, sampleRate, channels: 1, bitsPerSample: 16);
    }

    private static double Shape(DrumType type, double t, double frequency,
                                double envelope, Random rng)
    {
        return type switch
        {
            // Kick: pitch drops from ~3× fundamental to fundamental (20 rad/s)
            DrumType.Kick =>
                Math.Sin(2 * Math.PI * (frequency * t
                    + (frequency / 10.0) * (1.0 - Math.Exp(-20.0 * t))))
                * envelope,

            // Snare: noise body + light tonal component
            DrumType.Snare =>
                ((rng.NextDouble() * 2.0 - 1.0) * 0.65
                 + Math.Sin(2 * Math.PI * frequency * t) * 0.35)
                * envelope,

            // Hi-Hat: pure broadband noise, shaped by envelope
            DrumType.HiHat =>
                (rng.NextDouble() * 2.0 - 1.0) * envelope,

            // Tom: pitch-dropping sine (slower than kick)
            DrumType.Tom =>
                Math.Sin(2 * Math.PI * (frequency * t
                    + (frequency / 5.0) * (1.0 - Math.Exp(-5.0 * t))))
                * envelope,

            // Cymbal / crash / ride: noise at moderate amplitude
            DrumType.Cymbal =>
                (rng.NextDouble() * 2.0 - 1.0) * envelope * 0.75,

            _ => 0.0
        };
    }

    private static byte[] WrapInWav(byte[] pcm, int sampleRate,
                                    short channels, short bitsPerSample)
    {
        int   dataSize   = pcm.Length;
        int   byteRate   = sampleRate * channels * bitsPerSample / 8;
        short blockAlign = (short)(channels * bitsPerSample / 8);
        var   wav        = new byte[44 + dataSize];

        // RIFF chunk descriptor
        Ascii (wav,  0, "RIFF");
        Int32 (wav,  4, 36 + dataSize);
        Ascii (wav,  8, "WAVE");

        // fmt sub-chunk
        Ascii  (wav, 12, "fmt ");
        Int32  (wav, 16, 16);            // sub-chunk size for PCM
        Int16  (wav, 20, 1);             // PCM = 1
        Int16  (wav, 22, channels);
        Int32  (wav, 24, sampleRate);
        Int32  (wav, 28, byteRate);
        Int16  (wav, 32, blockAlign);
        Int16  (wav, 34, bitsPerSample);

        // data sub-chunk
        Ascii (wav, 36, "data");
        Int32 (wav, 40, dataSize);
        Buffer.BlockCopy(pcm, 0, wav, 44, dataSize);

        return wav;
    }

    private static void Ascii(byte[] b, int o, string s)
        => System.Text.Encoding.ASCII.GetBytes(s).CopyTo(b, o);

    private static void Int32(byte[] b, int o, int v)
        => BitConverter.GetBytes(v).CopyTo(b, o);

    private static void Int16(byte[] b, int o, short v)
        => BitConverter.GetBytes(v).CopyTo(b, o);
}
#endif
