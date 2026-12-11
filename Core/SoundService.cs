using System;
using System.IO;
using System.Media;

namespace WinUI.Core;

/// <summary>
/// Synthesizes ultra-soft water-droplet and completion chime WAV buffers in memory
/// with zero external audio files required.
/// </summary>
internal static class SoundService
{
    private static readonly byte[] DropletWav = BuildToneWav(freqStart: 640, freqEnd: 920, durationMs: 42, amplitude: 0.14);
    private static readonly byte[] ChimeWav = BuildToneWav(freqStart: 523, freqEnd: 784, durationMs: 240, amplitude: 0.22);

    public static bool Enabled { get; set; }

    public static void PlayDroplet()
    {
        if (!Enabled)
            return;
        PlayAsync(DropletWav);
    }

    public static void PlayChime()
    {
        if (!Enabled)
            return;
        PlayAsync(ChimeWav);
    }

    private static void PlayAsync(byte[] wav)
    {
        try
        {
            var stream = new MemoryStream(wav, writable: false);
            using var player = new SoundPlayer(stream);
            player.Play();
        }
        catch
        {
            // Ignore audio device errors.
        }
    }

    private static byte[] BuildToneWav(double freqStart, double freqEnd, int durationMs, double amplitude)
    {
        const int sampleRate = 22050;
        int samples = sampleRate * durationMs / 1000;
        int dataBytes = samples * 2;

        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms);

        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);

        double phase = 0;
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / samples;
            double env = Math.Sin(Math.PI * t) * (1.0 - t * 0.55);
            double freq = freqStart + (freqEnd - freqStart) * t;
            phase += 2.0 * Math.PI * freq / sampleRate;
            short sample = (short)(Math.Sin(phase) * env * amplitude * short.MaxValue);
            bw.Write(sample);
        }

        return ms.ToArray();
    }
}
