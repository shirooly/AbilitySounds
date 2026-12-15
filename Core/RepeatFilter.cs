using System.Collections.Generic;

namespace AbilitySounds.Core;

public sealed class RepeatFilter(long windowMs = 200)
{
    private readonly Dictionary<(uint Caster, uint Action), long> last = new();

    public bool ShouldPlay(uint caster, uint action, long nowMs)
    {
        if (last.TryGetValue((caster, action), out var then) && nowMs - then < windowMs)
            return false;

        if (last.Count > 512) last.Clear();
        last[(caster, action)] = nowMs;
        return true;
    }
}
