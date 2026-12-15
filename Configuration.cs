using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace AbilitySounds;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool EnableSound { get; set; } = true;
    public bool PlayForMe { get; set; } = true;
    public bool PlayForOthers { get; set; }

    public int MasterVolume { get; set; } = 80;

    public List<AbilityEntry> Abilities { get; set; } = new();
}

[Serializable]
public sealed class AbilityEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint JobId { get; set; }
    public uint ActionId { get; set; }
    public bool Enabled { get; set; } = true;

    public int Volume { get; set; } = 100;

    public string? NormalFile { get; set; }
    public string? NormalName { get; set; }
    public string? CritFile { get; set; }
    public string? CritName { get; set; }
}
