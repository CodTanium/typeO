using System;
using System.Collections.Generic;

namespace TypeO.Core
{
    public enum StatId
    {
        MaxHealth, Armor, Damage, CritChance, CritDamage, AttackSpeed, MoveSpeed,
        CooldownReduction, ResourceGen, DamageReduction, MaxPoise, Mass, HealthRegen,
        ResistPhysical, ResistFire, ResistCold, ResistLightning, ResistPoison, ResistShadow, ResistHoly,
        Count
    }

    public struct StatMod
    {
        public StatId Stat; public float Flat; public float Pct; public string Source;
        public StatMod(StatId stat, float flat, float pct, string source) { Stat = stat; Flat = flat; Pct = pct; Source = source; }
    }

    /// <summary>Final = (base + sum flat) * (1 + sum pct). Mods are tagged by source so items/buffs can be removed cleanly.</summary>
    public sealed class Stats
    {
        readonly float[] _base = new float[(int)StatId.Count];
        readonly float[] _final = new float[(int)StatId.Count];
        readonly List<StatMod> _mods = new List<StatMod>();
        bool _dirty = true;

        public Stats()
        {
            Set(StatId.CritDamage, 0.5f);   // +50% on crit
            Set(StatId.AttackSpeed, 1f);
            Set(StatId.Mass, 1f);
        }

        public Stats Set(StatId s, float v) { _base[(int)s] = v; _dirty = true; return this; }
        public float Base(StatId s) => _base[(int)s];
        public void Add(StatMod m) { _mods.Add(m); _dirty = true; }
        public int RemoveSource(string source) { int n = _mods.RemoveAll(m => m.Source == source); if (n > 0) _dirty = true; return n; }

        public float this[StatId s] { get { if (_dirty) Recalc(); return _final[(int)s]; } }

        void Recalc()
        {
            var flat = new float[_final.Length]; var pct = new float[_final.Length];
            foreach (var m in _mods) { flat[(int)m.Stat] += m.Flat; pct[(int)m.Stat] += m.Pct; }
            for (int i = 0; i < _final.Length; i++) _final[i] = (_base[i] + flat[i]) * (1f + pct[i]);
            _dirty = false;
        }

        public static StatId ResistFor(DamageType t) => t switch
        {
            DamageType.Physical => StatId.ResistPhysical, DamageType.Fire => StatId.ResistFire,
            DamageType.Cold => StatId.ResistCold, DamageType.Lightning => StatId.ResistLightning,
            DamageType.Poison => StatId.ResistPoison, DamageType.Shadow => StatId.ResistShadow,
            _ => StatId.ResistHoly
        };
    }
}
