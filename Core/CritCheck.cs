using System.Collections.Generic;

namespace AbilitySounds.Core;

public readonly record struct EffectSample(byte Type, byte Param0, byte Param1);

public static class CritCheck
{
    private const byte Damage = 3;
    private const byte Heal = 4;
    private const byte BlockedDamage = 5;
    private const byte ParriedDamage = 6;
    private const byte CritFlag = 0x20;

    public static bool IsCritical(IEnumerable<EffectSample> effects)
    {
        var anyDamage = false;
        var critDamage = false;
        var critHeal = false;

        foreach (var e in effects)
        {
            switch (e.Type)
            {
                case Damage:
                case BlockedDamage:
                case ParriedDamage:
                    anyDamage = true;
                    critDamage |= (e.Param0 & CritFlag) != 0;
                    break;
                case Heal:
                    critHeal |= (e.Param1 & CritFlag) != 0;
                    break;
            }
        }

        return anyDamage ? critDamage : critHeal;
    }
}
