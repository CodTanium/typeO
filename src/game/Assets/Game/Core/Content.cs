using System;
using System.Collections.Generic;

namespace TypeO.Core
{
    /// <summary>The Warden kit (first class). Defaults here; Resources/Data/warden.json can override in the Unity layer.</summary>
    public static class WardenKit
    {
        public static AbilityDef Cleave() => new AbilityDef
        { Id = "cleave", Name = "Cleave", Windup = 0.12f, Active = 0.08f, Recovery = 0.18f, Range = 2.4f, ArcDegrees = 150f,
          Damage = 18f, Force = 2.5f, Poise = 12f, Weight = 0.3f, Generate = 8f, Lunge = 0.35f, MoveLock = 0.8f };

        public static AbilityDef Sunder() => new AbilityDef
        { Id = "sunder", Name = "Sunder", Windup = 0.32f, Active = 0.1f, Recovery = 0.38f, Range = 2.8f, ArcDegrees = 100f,
          Damage = 38f, Force = 9f, Poise = 45f, Weight = 1f, Cost = 30f, Vulnerable = 3f, Lunge = 0.6f };

        public static AbilityDef LeapStrike() => new AbilityDef
        { Id = "leap", Name = "Leap Strike", Shape = AbilityShape.Leap, Windup = 0.15f, Active = 0.35f, Recovery = 0.3f,
          Range = 8f, Radius = 3f, ArcDegrees = 360f, Damage = 24f, Force = 7f, Poise = 30f, Weight = 0.8f, Cooldown = 8f, Stun = 0.6f };

        public static AbilityDef IronShout() => new AbilityDef
        { Id = "shout", Name = "Iron Shout", Shape = AbilityShape.Self, Windup = 0.1f, Active = 0.05f, Recovery = 0.2f,
          Damage = 0f, Cooldown = 20f, SelfDr = 0.4f, SelfDrTime = 4f, MoveLock = 0f };

        public static Stats BaseStats() => new Stats()
            .Set(StatId.MaxHealth, 220f).Set(StatId.Armor, 60f).Set(StatId.CritChance, 0.08f)
            .Set(StatId.MoveSpeed, 6f).Set(StatId.MaxPoise, 80f).Set(StatId.Mass, 2.5f).Set(StatId.HealthRegen, 1f);

        public const float DodgeCooldown = 1.2f, DodgeIFrames = 0.28f, DodgeDistance = 4.5f, DodgeTime = 0.3f;
    }

    public enum EnemyRole { Melee, Ranged, Brute, Swarm, Boss }

    [Serializable]
    public sealed class EnemyDef
    {
        public string Id = "", Name = ""; public EnemyRole Role;
        public float Health = 40f, Armor = 10f, MoveSpeed = 3.5f, Poise = 20f, Mass = 1f;
        public float SightRange = 12f, AttackRange = 1.8f, KeepDistance;   // ranged keep distance > 0
        public float Damage = 8f, Windup = 0.6f, Recovery = 0.6f, AttackCooldown = 1.4f, Force = 3f;
        public float Xp = 10f;
        // regional variants (guide Part 10): reuse another kind's model + a tint, and add an element to every hit
        public string Model = "";                      // empty = use Id
        public float TintR, TintG, TintB;              // all 0 = role default colour
        public DamageType HitType = DamageType.Physical;
        public float HitChill, HitBurnDps, HitPoisonDps;
        public float Height;                           // 0 = role default (swarm 1.2 m, melee 1.8, brute 2.8, boss 4.6)
        public string Fallback = "";                   // model to use when ModelId's pack is missing (empty = capsule)
        public string ModelId => string.IsNullOrEmpty(Model) ? Id : Model;

        public Stats ToStats() => new Stats().Set(StatId.MaxHealth, Health).Set(StatId.Armor, Armor)
            .Set(StatId.MoveSpeed, MoveSpeed).Set(StatId.MaxPoise, Poise).Set(StatId.Mass, Mass);

        /// <summary>Models that are not an enemy kind themselves (built from the owner's packs, Editor/MonsterRigs.cs).</summary>
        public static readonly string[] PackModels = { "troll", "mushroom", "villager_m", "villager_f", "monster09", "monster10", "mutant", "bookhead", "skel_warrior", "skel_mage" };
        public static bool ModelKnown(string id) => Defaults.ContainsKey(id) || Array.IndexOf(PackModels, id) >= 0;

        public static readonly Dictionary<string, EnemyDef> Defaults = new Dictionary<string, EnemyDef>
        {
            ["husk"] = new EnemyDef { Id = "husk", Name = "Hollow Husk", Role = EnemyRole.Melee, Damage = 10f },
            ["thrall"] = new EnemyDef { Id = "thrall", Name = "Bone Thrall", Role = EnemyRole.Swarm, Health = 18f, Poise = 5f, MoveSpeed = 4.6f, Damage = 4f, Windup = 0.4f, Xp = 4f, Mass = 0.6f },
            ["archer"] = new EnemyDef { Id = "archer", Name = "Gloam Archer", Role = EnemyRole.Ranged, Health = 30f, AttackRange = 11f, KeepDistance = 7f, Damage = 9f, Windup = 0.8f, AttackCooldown = 2f },
            ["brute"] = new EnemyDef { Id = "brute", Name = "Mire Brute", Role = EnemyRole.Brute, Model = "ghoul", Fallback = "troll", Height = 2.9f, Health = 140f, Armor = 60f, Poise = 90f, Mass = 4f, MoveSpeed = 2.6f, AttackRange = 2.6f, Damage = 22f, Windup = 1.0f, Force = 9f, Xp = 35f },
            ["frost_revenant"] = new EnemyDef { Id = "frost_revenant", Name = "Rime Revenant", Role = EnemyRole.Melee, Model = "husk", TintR = 0.55f, TintG = 0.75f, TintB = 1f, Health = 55f, Armor = 25f, MoveSpeed = 3f, Damage = 11f, Windup = 0.75f, HitType = DamageType.Cold, HitChill = 1.5f, Xp = 14f },
            ["mire_lurker"] = new EnemyDef { Id = "mire_lurker", Name = "Bog Lurker", Role = EnemyRole.Swarm, Model = "thrall", TintR = 0.45f, TintG = 0.6f, TintB = 0.25f, Health = 26f, Poise = 8f, MoveSpeed = 4.2f, Damage = 5f, Windup = 0.45f, Mass = 0.8f, HitType = DamageType.Poison, HitPoisonDps = 4f, Xp = 7f },
            ["ash_cinder"] = new EnemyDef { Id = "ash_cinder", Name = "Cinder Zealot", Role = EnemyRole.Ranged, Model = "archer", TintR = 1f, TintG = 0.5f, TintB = 0.25f, Health = 34f, AttackRange = 10f, KeepDistance = 6f, Damage = 8f, Windup = 0.7f, AttackCooldown = 1.8f, HitType = DamageType.Fire, HitBurnDps = 5f, Xp = 12f },
            // owner's monster packs (2026-12-03); models built by Editor/MonsterRigs.cs, the game falls back to capsules without them
            ["goblin"] = new EnemyDef { Id = "goblin", Name = "Gloam Goblin", Role = EnemyRole.Swarm, Health = 22f, Poise = 6f, MoveSpeed = 4.4f, Damage = 5f, Windup = 0.45f, Mass = 0.7f, Xp = 5f, Height = 1.3f },
            ["hobgoblin"] = new EnemyDef { Id = "hobgoblin", Name = "Hobgoblin Reaver", Role = EnemyRole.Melee, Health = 62f, Armor = 22f, Poise = 30f, Mass = 1.6f, Damage = 12f, Windup = 0.7f, Xp = 15f, Height = 1.9f },
            ["wolf"] = new EnemyDef { Id = "wolf", Name = "Grave Wolf", Role = EnemyRole.Swarm, Health = 24f, Poise = 6f, MoveSpeed = 5.2f, Damage = 6f, Windup = 0.35f, Mass = 0.8f, Xp = 6f, Height = 1.1f },
            ["treant"] = new EnemyDef { Id = "treant", Name = "Rotwood Treant", Role = EnemyRole.Brute, Health = 180f, Armor = 50f, Poise = 110f, Mass = 5f, MoveSpeed = 2.2f, AttackRange = 2.8f, Damage = 24f, Windup = 1.1f, Force = 10f, Xp = 40f, Height = 3.2f },
            ["watcher"] = new EnemyDef { Id = "watcher", Name = "Mire Watcher", Role = EnemyRole.Ranged, Health = 32f, AttackRange = 10f, KeepDistance = 6f, Damage = 8f, Windup = 0.8f, AttackCooldown = 2f, HitType = DamageType.Poison, HitPoisonDps = 4f, Xp = 12f, Height = 1.0f },
            ["imp"] = new EnemyDef { Id = "imp", Name = "Cinder Imp", Role = EnemyRole.Swarm, Fallback = "monster09", Health = 20f, Poise = 5f, MoveSpeed = 4.8f, Damage = 5f, Windup = 0.4f, Mass = 0.6f, HitType = DamageType.Fire, HitBurnDps = 3f, Xp = 6f, Height = 1.2f },
            ["puglin"] = new EnemyDef { Id = "puglin", Name = "Bog Puglin", Role = EnemyRole.Swarm, Fallback = "goblin", Health = 26f, Poise = 8f, MoveSpeed = 4.2f, Damage = 6f, Windup = 0.45f, Mass = 0.8f, Xp = 6f, Height = 1.2f },
            ["ember_wraith"] = new EnemyDef { Id = "ember_wraith", Name = "Ember Wraith", Role = EnemyRole.Ranged, Model = "monster09", Fallback = "archer", Health = 36f, AttackRange = 10f, KeepDistance = 6f, Damage = 9f, Windup = 0.75f, AttackCooldown = 1.9f, HitType = DamageType.Fire, HitBurnDps = 5f, Xp = 14f, Height = 1.9f },
            ["bone_crawler"] = new EnemyDef { Id = "bone_crawler", Name = "Bone Crawler", Role = EnemyRole.Swarm, Model = "monster10", Fallback = "thrall", Health = 24f, Poise = 6f, MoveSpeed = 4.6f, Damage = 5f, Windup = 0.4f, Mass = 0.7f, HitType = DamageType.Poison, HitPoisonDps = 3f, Xp = 6f, Height = 0.9f },
            ["ghoul"] = new EnemyDef { Id = "ghoul", Name = "Grave Ghoul", Role = EnemyRole.Melee, Fallback = "husk", Health = 95f, Armor = 30f, Poise = 45f, Mass = 2.2f, MoveSpeed = 3.2f, AttackRange = 2.2f, Damage = 16f, Windup = 0.8f, Force = 6f, Xp = 24f, Height = 2.3f },
            ["flayed_one"] = new EnemyDef { Id = "flayed_one", Name = "Flayed One", Role = EnemyRole.Melee, Model = "mutant", Fallback = "husk", Health = 70f, Armor = 15f, Poise = 30f, MoveSpeed = 4.4f, AttackRange = 2.2f, Damage = 13f, Windup = 0.55f, Xp = 20f, Height = 2.2f },
            ["tome_horror"] = new EnemyDef { Id = "tome_horror", Name = "Tome Horror", Role = EnemyRole.Melee, Model = "bookhead", Fallback = "husk", Health = 75f, Armor = 20f, Poise = 35f, Damage = 13f, Windup = 0.7f, Xp = 18f, Height = 2.0f },
            ["cyclops"] = new EnemyDef { Id = "cyclops", Name = "Hill Cyclops", Role = EnemyRole.Brute, Fallback = "troll", Health = 210f, Armor = 55f, Poise = 120f, Mass = 6f, MoveSpeed = 2.3f, AttackRange = 3f, Damage = 26f, Windup = 1.15f, Force = 11f, Xp = 45f, Height = 3.3f },
            ["grave_knight"] = new EnemyDef { Id = "grave_knight", Name = "Grave Knight", Role = EnemyRole.Melee, Model = "skel_warrior", Fallback = "mutant", Health = 70f, Armor = 45f, Poise = 40f, Mass = 1.8f, Damage = 13f, Windup = 0.75f, Xp = 18f, Height = 1.9f },
            ["bone_hexer"] = new EnemyDef { Id = "bone_hexer", Name = "Bone Hexer", Role = EnemyRole.Ranged, Model = "skel_mage", Fallback = "archer", Health = 30f, AttackRange = 11f, KeepDistance = 7f, Damage = 9f, Windup = 0.85f, AttackCooldown = 2.1f, HitType = DamageType.Cold, HitChill = 1.2f, Xp = 13f, Height = 1.9f },
            ["minotaur"] = new EnemyDef { Id = "minotaur", Name = "Horned Brute", Role = EnemyRole.Brute, Fallback = "cyclops", Health = 190f, Armor = 50f, Poise = 110f, Mass = 5f, MoveSpeed = 2.8f, AttackRange = 2.8f, Damage = 25f, Windup = 1.0f, Force = 11f, Xp = 42f, Height = 3.0f },
            ["werewolf"] = new EnemyDef { Id = "werewolf", Name = "Moon-Cursed", Role = EnemyRole.Melee, Fallback = "ghoul", Health = 66f, Armor = 15f, Poise = 30f, MoveSpeed = 4.8f, AttackRange = 2f, Damage = 12f, Windup = 0.5f, Xp = 18f, Height = 2.2f },
            ["warden_of_ash"] = new EnemyDef { Id = "warden_of_ash", Name = "The Ashen Abbot", Role = EnemyRole.Boss, Health = 1400f, Armor = 80f, Poise = 400f, Mass = 12f, MoveSpeed = 3f, AttackRange = 3.2f, Damage = 30f, Windup = 1.1f, Force = 12f, SightRange = 30f, Xp = 400f },
        };
    }

    /// <summary>Elite modifiers (guide Part 10). Each changes numbers and, in the Unity layer, adds a behaviour + colour.</summary>
    public enum EliteAffix { Swift, Brutal, Warded, MoltenTrail, Summoner, Vampiric }

    public static class Elites
    {
        /// <summary>All of an elite's affixes: the x2.5 health bonus once, then each affix.</summary>
        public static void ApplyAll(Stats s, EliteAffix[] affixes)
        {
            if (affixes == null || affixes.Length == 0) return;
            s.Add(new StatMod(StatId.MaxHealth, 0f, 1.5f, "elite"));   // all elites: x2.5 health (once, not per affix)
            foreach (var a in affixes) Apply(s, a);
        }

        /// <summary>One affix's own effect (no health bonus: see ApplyAll).</summary>
        public static void Apply(Stats s, EliteAffix a)
        {
            const string src = "elite";
            switch (a)
            {
                case EliteAffix.Swift: s.Add(new StatMod(StatId.MoveSpeed, 0f, 0.5f, src)); s.Add(new StatMod(StatId.AttackSpeed, 0f, 0.3f, src)); break;
                case EliteAffix.Brutal: s.Add(new StatMod(StatId.Damage, 0.6f, 0f, src)); break;
                case EliteAffix.Warded: s.Add(new StatMod(StatId.DamageReduction, 0.35f, 0f, src)); s.Add(new StatMod(StatId.MaxPoise, 0f, 1f, src)); break;
                case EliteAffix.Vampiric: s.Add(new StatMod(StatId.HealthRegen, 6f, 0f, src)); break;
            }
        }
        public static EliteAffix[] Roll(Rng rng, int count)
        {
            var all = (EliteAffix[])Enum.GetValues(typeof(EliteAffix));
            var pick = new List<EliteAffix>();
            while (pick.Count < Math.Min(count, all.Length)) { var a = all[rng.Range(0, all.Length)]; if (!pick.Contains(a)) pick.Add(a); }
            return pick.ToArray();
        }
    }

    /// <summary>Boss phases at 66% and 33% health; each phase unlocks attacks and speeds the boss up.</summary>
    public static class BossPhases
    {
        public static int PhaseFor(float healthFraction) => healthFraction > 0.66f ? 1 : healthFraction > 0.33f ? 2 : 3;
    }
}
