using System;
using System.Collections.Generic;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace AbilitySounds.Audio;

/// <summary>decodes the sound into memory</summary>
public sealed class CachedSound
{
    public const int SampleRate = 48000;
    public const int Channels = 2;
    public const int MaxSeconds = 60;

    public float[] Samples { get; }

    public CachedSound(float[] samples) => Samples = samples;

    /// <summary>Converts any source to 48 kHz stereo and reads it, up to <see cref="MaxSeconds"/>.</summary>
    public static CachedSound Read(ISampleProvider source)
    {
        var channels = source.WaveFormat.Channels;
        if (source.WaveFormat.SampleRate != SampleRate)
            source = new WdlResamplingSampleProvider(source, SampleRate);

        var limit = SampleRate * Channels * MaxSeconds;
        var output = new List<float>();
        var buffer = new float[4096 * channels];
        int read;

        while (output.Count < limit && (read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            // Mono is copied to both ears; anything beyond two channels is dropped.
            for (var i = 0; i + channels <= read && output.Count < limit; i += channels)
            {
                output.Add(buffer[i]);
                output.Add(buffer[channels > 1 ? i + 1 : i]);
            }
        }

        if (output.Count == 0)
            throw new InvalidOperationException("The file contains no audio.");

        return new CachedSound(output.ToArray());
    }
}
