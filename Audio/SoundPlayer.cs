using System;
using Dalamud.Plugin.Services;
using NAudio.Wave;

namespace AbilitySounds.Audio;

/// <summary>owns the audio output</summary>
public sealed class SoundPlayer : IDisposable
{
    private readonly IPluginLog log;
    private readonly VoiceMixer mixer = new();
    private WaveOutEvent? output;
    private readonly object gate = new();
    private long retryAfter;

    public SoundPlayer(IPluginLog log)
    {
        this.log = log;
        EnsureOutput();
    }

    public float MasterVolume
    {
        set => mixer.MasterVolume = value;
    }

    public void Play(CachedSound sound, float volume)
    {
        if (EnsureOutput())
            mixer.Play(sound, volume);
    }

    public void StopAll() => mixer.StopAll();

    private bool EnsureOutput()
    {
        lock (gate) return EnsureOutputLocked();
    }

    private bool EnsureOutputLocked()
    {
         
        if (output is { PlaybackState: PlaybackState.Playing })
            return true;

        if (Environment.TickCount64 < retryAfter)
            return false;

        try
        {
            output?.Dispose();
            mixer.StopAll();
            output = new WaveOutEvent { DesiredLatency = 90, NumberOfBuffers = 3 };
            output.Init(mixer, true);
            output.Play();
            return true;
        }
        catch (Exception e)
        {
            log.Error(e, "Could not open an audio output device");
            output?.Dispose();
            output = null;
            retryAfter = Environment.TickCount64 + 5000;
            return false;
        }
    }

    public void Dispose()
    {
        mixer.StopAll();
        output?.Dispose();
        output = null;
    }
}
