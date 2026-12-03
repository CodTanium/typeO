using System;
using System.Collections.Generic;

namespace TypeO.Core
{
    /// <summary>XP to next level: 100 * L^1.6 (rounded). Level cap 50 for the base game.</summary>
    public sealed class Progression
    {
        public const int MaxLevel = 50;
        public int Level { get; private set; } = 1;
        public float Xp { get; private set; }
        public int SkillPoints { get; private set; }
        public event Action<int> LevelUp;

        public static float XpToNext(int level) => (float)Math.Round(100.0 * Math.Pow(level, 1.6));

        public void AddXp(float amount)
        {
            if (Level >= MaxLevel || amount <= 0f) return;
            Xp += amount;
            while (Level < MaxLevel && Xp >= XpToNext(Level))
            {
                Xp -= XpToNext(Level); Level++; SkillPoints++;
                LevelUp?.Invoke(Level);
            }
            if (Level >= MaxLevel) Xp = 0f;
        }
        public bool SpendPoint() { if (SkillPoints <= 0) return false; SkillPoints--; return true; }
        public void RefundPoints(int n) { if (n > 0) SkillPoints += n; }
        /// <summary>From a save file (already validated by SaveData.Parse).</summary>
        public void Restore(int level, float xp, int points)
        { Level = Math.Max(1, Math.Min(MaxLevel, level)); Xp = Math.Max(0f, xp); SkillPoints = Math.Max(0, points); }
    }

    public enum ItemSlot { Weapon, Helm, Chest, Gloves, Legs, Boots, Amulet, Ring }

    [Serializable]
    public sealed class Item
    {
        public string Name = ""; public ItemSlot Slot; public Rarity Rarity; public int ItemLevel;
        public List<StatMod> Mods = new List<StatMod>();
        public float Power;   // single number for "is this an upgrade?" (guide Part 17)
    }

    /// <summary>Rarity weights and affix counts. Magic 1-2 affixes, Rare 3-4, Legendary 4 + a power (later).</summary>
    public static class Loot
    {
        static readonly float[] Weights = { 60f, 28f, 10f, 1.8f, 0.2f, 0f };   // Relic only from bosses
        static readonly StatId[] Rollable = { StatId.Damage, StatId.Armor, StatId.MaxHealth, StatId.CritChance, StatId.CritDamage, StatId.AttackSpeed, StatId.MoveSpeed, StatId.CooldownReduction, StatId.ResourceGen, StatId.ResistFire, StatId.ResistCold, StatId.ResistPoison };

        public static Rarity RollRarity(Rng rng, float magicFind = 0f, bool boss = false)
        {
            var w = (float[])Weights.Clone();
            for (int i = 1; i < w.Length; i++) w[i] *= 1f + magicFind;
            if (boss) { w[0] = 0f; w[1] *= 0.5f; w[3] *= 4f; w[4] *= 4f; w[5] = 0.5f; }
            float total = 0; foreach (var x in w) total += x;
            float r = rng.Next01() * total;
            for (int i = 0; i < w.Length; i++) { if (r < w[i]) return (Rarity)i; r -= w[i]; }
            return Rarity.Common;
        }

        public static int AffixCount(Rarity r, Rng rng) => r switch
        {
            Rarity.Common => 0, Rarity.Magic => rng.Range(1, 3), Rarity.Rare => rng.Range(3, 5), _ => 4
        };

        public static Item Roll(Rng rng, int itemLevel, bool boss = false)
        {
            var it = new Item { Slot = (ItemSlot)rng.Range(0, 8), Rarity = RollRarity(rng, 0f, boss), ItemLevel = itemLevel };
            int n = AffixCount(it.Rarity, rng);
            var used = new HashSet<StatId>();
            float scale = 1f + itemLevel * 0.08f;
            while (used.Count < n)
            {
                var s = Rollable[rng.Range(0, Rollable.Length)];
                if (!used.Add(s)) continue;
                float v = s switch
                {
                    StatId.MaxHealth => rng.Range(10f, 25f) * scale, StatId.Armor => rng.Range(8f, 20f) * scale,
                    StatId.MoveSpeed => rng.Range(0.02f, 0.08f), StatId.CritChance => rng.Range(0.01f, 0.05f),
                    _ => rng.Range(0.03f, 0.12f)
                };
                bool pct = s == StatId.MoveSpeed;   // move speed rolls as %
                it.Mods.Add(new StatMod(s, pct ? 0f : v, pct ? v : 0f, "item"));
                it.Power += v * (s == StatId.MaxHealth || s == StatId.Armor ? 0.5f : 100f);
            }
            it.Power += itemLevel * 2f + (int)it.Rarity * 10f;
            it.Name = $"{it.Rarity} {it.Slot}";
            return it;
        }
    }
}
