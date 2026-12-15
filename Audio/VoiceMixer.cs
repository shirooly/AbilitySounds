using System;
using System.Collections.Generic;
using NAudio.Wave;

namespace AbilitySounds.Audio;

/// <summary>
/// mixes any number of sounds into one output stream
/// </summary>
public sealed class VoiceMixer : ISampleProvider
{
    /// <summary>Safety limit</summary>
    public const int MaxVoices = 48;

    private sealed class Voice(CachedSound sound, float volume)
    {
        public readonly CachedSound Sound = sound;
        public readonly float Volume = volume;
        public int Position;
    }

    private readonly List<Voice> voices = new();
    private readonly object gate = new();
    private volatile float masterVolume = 1f;

    public WaveFormat WaveFormat { get; } =
        WaveFormat.CreateIeeeFloatWaveFormat(CachedSound.SampleRate, CachedSound.Channels);

    public float MasterVolume
    {
        get => masterVolume;
        set => masterVolume = Math.Clamp(value, 0f, 1f);
    }

    public int ActiveVoices
    {
        get { lock (gate) return voices.Count; }
    }

    public void Play(CachedSound sound, float volume)
    {
        lock (gate)
        {
            if (voices.Count < MaxVoices)
                voices.Add(new Voice(sound, volume));
        }
    }

    public void StopAll()
    {
        lock (gate) voices.Clear();
    }

    public int Read(float[] buffer, int offset, int count)
    {
        Array.Clear(buffer, offset, count);

        lock (gate)
        {
            for (var v = voices.Count - 1; v >= 0; v--)
            {
                var voice = voices[v];
                var samples = voice.Sound.Samples;
                var length = Math.Min(count, samples.Length - voice.Position);

                for (var i = 0; i < length; i++)
                    buffer[offset + i] += samples[voice.Position + i] * voice.Volume;

                voice.Position += length;
                if (voice.Position >= samples.Length)
                    voices.RemoveAt(v);
            }
        }

        var master = masterVolume;
        for (var i = offset; i < offset + count; i++)
            buffer[i] = Math.Clamp(buffer[i] * master, -1f, 1f);

        // Always report a full buffer so the output device stays open while idle.
        return count;
    }
}
