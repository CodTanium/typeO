using System;

namespace TypeO.Core
{
    /// <summary>What an attack carries before the defender's numbers are applied.</summary>
    public struct HitSpec
    {
        public float BaseDamage;      // weapon/skill damage before modifiers
        public DamageType Type;
        public float Force;           // knockback impulse (divided by defender mass)
        public float PoiseDamage;     // breaks poise -> stagger
        public float Weight;          // 0 light .. 1 heavy: drives hit-stop length and reaction size
        public float ApplyChill;      // chill stacks added (5 stacks = freeze)
        public float ApplyBurnDps, ApplyPoisonDps;
    }

    public struct DamageResult
    {
        public float Amount; public bool Crit; public DamageType Type; public float Force; public float PoiseDamage; public float Weight;
    }

    public static class DamageCalc
    {
        public const float ArmorK = 200f;          // armor reduction = armor / (armor + K)
        public const float MaxResist = 0.75f, MaxArmorDR = 0.85f, VulnerableBonus = 0.2f;

        public static float ArmorReduction(float armor) => armor <= 0 ? 0 : Math.Min(MaxArmorDR, armor / (armor + ArmorK));

        /// <summary>attacker may be null (traps). Order: base -> attacker % -> crit -> vulnerable -> resist -> armor (physical only) -> flat DR.</summary>
        public static DamageResult Resolve(in HitSpec hit, Stats attacker, Stats defender, StatusSet defenderStatus, Rng rng)
        {
            float dmg = hit.BaseDamage;
            bool crit = false;
            if (attacker != null)
            {
                dmg *= 1f + attacker[StatId.Damage];
                if (rng.Chance(MathX.Clamp01(attacker[StatId.CritChance]))) { crit = true; dmg *= 1f + attacker[StatId.CritDamage]; }
            }
            if (defenderStatus != null && defenderStatus.Vulnerable) dmg *= 1f + VulnerableBonus;
            float res = MathX.Clamp(defender[Stats.ResistFor(hit.Type)], -1f, MaxResist);
            dmg *= 1f - res;
            if (hit.Type == DamageType.Physical) dmg *= 1f - ArmorReduction(defender[StatId.Armor]);
            float dr = MathX.Clamp(defender[StatId.DamageReduction] + (defenderStatus?.ExtraDamageReduction ?? 0f), 0f, 0.9f);
            dmg *= 1f - dr;
            return new DamageResult
            {
                Amount = Math.Max(0f, dmg), Crit = crit, Type = hit.Type,
                Force = hit.Force / Math.Max(0.1f, defender[StatId.Mass]),
                PoiseDamage = hit.PoiseDamage * (crit ? 1.5f : 1f), Weight = hit.Weight
            };
        }

        /// <summary>Hit-stop seconds: light 0.05, heavy 0.12, crit +30%. Feel number, tuned in DESIGN.md.</summary>
        public static float HitStop(float weight, bool crit) => (0.05f + 0.07f * MathX.Clamp01(weight)) * (crit ? 1.3f : 1f);
    }
}
