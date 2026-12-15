using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NAudio.Wave;

namespace AbilitySounds.Audio;

/// <summary>copies imported files into the plugin's folder and keeps them decoded in memory.</summary>
internal sealed class SoundLibrary
{
    private readonly Plugin plugin;
    private readonly string folder;
    private readonly ConcurrentDictionary<string, CachedSound> cache = new();
    private readonly ConcurrentQueue<Action> finished = new();

    /// <summary>Last import or load problem, shown in the main window.</summary>
    public string? Error { get; set; }

    public SoundLibrary(Plugin plugin)
    {
        this.plugin = plugin;
        folder = Path.Combine(Plugin.PluginInterface.ConfigDirectory.FullName, "sounds");
        Directory.CreateDirectory(folder);

        var saved = plugin.Config.Abilities
            .SelectMany(a => new[] { a.NormalFile, a.CritFile })
            .OfType<string>()
            .ToList();
        Task.Run(() => Preload(saved));
    }

    public CachedSound? Get(string? file)
        => file != null && cache.TryGetValue(file, out var sound) ? sound : null;

    /// <summary>copies and decodes in the background</summary>
    public void Import(Guid entryId, bool crit, string sourcePath)
    {
        Error = null;
        Task.Run(() =>
        {
            var name = Guid.NewGuid().ToString("N") + Path.GetExtension(sourcePath).ToLowerInvariant();
            var target = Path.Combine(folder, name);
            try
            {
                File.Copy(sourcePath, target);
                cache[name] = Decode(target);
                finished.Enqueue(() => Assign(entryId, crit, name, Path.GetFileName(sourcePath)));
            }
            catch (Exception e)
            {
                Plugin.Log.Error(e, "Import failed for {Path}", sourcePath);
                TryDelete(target);
                finished.Enqueue(() => Error = $"Could not import {Path.GetFileName(sourcePath)}: {e.Message}");
            }
        });
    }

    /// <summary>called on the UI thread</summary>
    public void ApplyFinishedImports()
    {
        while (finished.TryDequeue(out var action))
            action();
    }

    public void Delete(string? file)
    {
        if (file == null) return;
        cache.TryRemove(file, out _);
        TryDelete(Path.Combine(folder, file));
    }

    private void Assign(Guid entryId, bool crit, string file, string originalName)
    {
        var entry = plugin.Config.Abilities.FirstOrDefault(a => a.Id == entryId);
        if (entry == null)
        {
            Delete(file);
            return;
        }

        if (crit)
        {
            Delete(entry.CritFile);
            (entry.CritFile, entry.CritName) = (file, originalName);
        }
        else
        {
            Delete(entry.NormalFile);
            (entry.NormalFile, entry.NormalName) = (file, originalName);
        }

        plugin.SaveConfig();
    }

    private void Preload(List<string> files)
    {
        foreach (var file in files)
        {
            try
            {
                cache[file] = Decode(Path.Combine(folder, file));
            }
            catch (Exception e)
            {
                Plugin.Log.Error(e, "Could not load saved sound {File}", file);
                finished.Enqueue(() => Error = "A saved sound could not be loaded. Import it again (see /xllog).");
            }
        }
    }

    private static CachedSound Decode(string path)
    {
        using var reader = new MediaFoundationReader(path);
        return CachedSound.Read(reader.ToSampleProvider());
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not delete {Path}", path);
        }
    }
}
