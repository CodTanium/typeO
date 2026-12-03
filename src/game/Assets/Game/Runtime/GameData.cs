using System;
using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Data-driven tuning (guide 26.5): Resources/Data/enemies.json and warden.json override the Core defaults.
    /// Edit the JSON to tune feel without code; missing files or bad JSON fall back to the defaults (logged).
    /// The JSON is generated from the defaults by tests/CoreTests ("dotnet run -- export"), so both start identical.
    /// </summary>
    public static class GameData
    {
        [Serializable] public sealed class EnemyFile { public EnemyDef[] Enemies = new EnemyDef[0]; }
        [Serializable] public sealed class AbilityFile { public AbilityDef[] Abilities = new AbilityDef[0]; }

        static Dictionary<string, AbilityDef> _abilities;
        static bool _loaded;

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _abilities = new Dictionary<string, AbilityDef>();
            try
            {
                var e = Resources.Load<TextAsset>("Data/enemies");
                if (e != null) foreach (var d in JsonUtility.FromJson<EnemyFile>(e.text).Enemies) if (!string.IsNullOrEmpty(d.Id)) EnemyDef.Defaults[d.Id] = d;
                var w = Resources.Load<TextAsset>("Data/warden");
                if (w != null) foreach (var a in JsonUtility.FromJson<AbilityFile>(w.text).Abilities) if (!string.IsNullOrEmpty(a.Id)) _abilities[a.Id] = a;
                Debug.Log($"[game] data loaded: {EnemyDef.Defaults.Count} enemies, {_abilities.Count} abilities");
            }
            catch (Exception ex) { Debug.LogWarning("[game] data load failed, using defaults: " + ex.Message); }
        }

        public static AbilityDef Ability(string id, Func<AbilityDef> fallback)
        {
            Load();
            return _abilities.TryGetValue(id, out var a) ? a : fallback();
        }
    }
}
