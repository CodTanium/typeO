using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TypeO.Core
{
    /// <summary>
    /// Save system (guide 26.6): plain text, versioned, with a checksum. Writes save.tmp, keeps the previous file as
    /// save.bak, then swaps. Load validates the checksum and falls back to the backup, so a crash mid-write never loses
    /// a character. No engine types: tested in tests/CoreTests.
    /// </summary>
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;
        public int Version = CurrentVersion, Level = 1, SkillPoints, Gold, Materials;
        public float Xp, HealthFraction = 1f;
        public string Map = "";
        public List<Item> Bag = new List<Item>();
        public List<Item> Equipped = new List<Item>();
        public Dictionary<string, int> Tree = new Dictionary<string, int>();
        public Dictionary<string, string> Quests = new Dictionary<string, string>();   // QuestLog.Snapshot

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("version=").Append(Version).Append('\n');
            sb.Append("level=").Append(Level).Append('\n');
            sb.Append("xp=").Append(Xp.ToString("R", Inv)).Append('\n');
            sb.Append("points=").Append(SkillPoints).Append('\n');
            sb.Append("gold=").Append(Gold).Append('\n');
            sb.Append("materials=").Append(Materials).Append('\n');
            sb.Append("health=").Append(HealthFraction.ToString("R", Inv)).Append('\n');
            sb.Append("map=").Append(Map.Replace("\n", "")).Append('\n');
            foreach (var kv in Tree) sb.Append("tree=").Append(kv.Key).Append(':').Append(kv.Value).Append('\n');
            foreach (var kv in Quests) sb.Append("quest=").Append(kv.Key).Append('|').Append(kv.Value).Append('\n');
            foreach (var it in Bag) sb.Append("bag=").Append(ItemLine(it)).Append('\n');
            foreach (var it in Equipped) sb.Append("eq=").Append(ItemLine(it)).Append('\n');
            var body = sb.ToString();
            return body + "checksum=" + Checksum(body) + "\n";
        }

        static string ItemLine(Item it)
        {
            var sb = new StringBuilder();
            sb.Append((int)it.Slot).Append('|').Append((int)it.Rarity).Append('|').Append(it.ItemLevel).Append('|')
              .Append(it.Power.ToString("R", Inv)).Append('|').Append(it.Name.Replace("|", "/"));
            foreach (var m in it.Mods) sb.Append('|').Append((int)m.Stat).Append(',').Append(m.Flat.ToString("R", Inv)).Append(',').Append(m.Pct.ToString("R", Inv));
            return sb.ToString();
        }

        static Item ParseItem(string s)
        {
            var p = s.Split('|');
            var it = new Item { Slot = (ItemSlot)int.Parse(p[0], Inv), Rarity = (Rarity)int.Parse(p[1], Inv), ItemLevel = int.Parse(p[2], Inv), Power = float.Parse(p[3], Inv), Name = p[4] };
            for (int i = 5; i < p.Length; i++)
            {
                var m = p[i].Split(',');
                it.Mods.Add(new StatMod((StatId)int.Parse(m[0], Inv), float.Parse(m[1], Inv), float.Parse(m[2], Inv), "item"));
            }
            return it;
        }

        /// <summary>FNV-1a 32 bit over the text before the checksum line.</summary>
        public static string Checksum(string body)
        {
            uint h = 2166136261;
            foreach (char c in body) { h ^= c; h *= 16777619; }
            return h.ToString("x8");
        }

        /// <summary>Parse + validate. Returns null (with the reason) for a corrupt, tampered or too-new file.</summary>
        public static SaveData Parse(string text, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(text)) { error = "empty"; return null; }
            int ci = text.LastIndexOf("checksum=", StringComparison.Ordinal);
            if (ci < 0) { error = "no checksum"; return null; }
            var body = text.Substring(0, ci);
            if (Checksum(body) != text.Substring(ci + 9).Trim()) { error = "checksum mismatch"; return null; }
            var d = new SaveData();
            try
            {
                foreach (var raw in body.Split('\n'))
                {
                    if (raw.Length == 0) continue;
                    int eq = raw.IndexOf('='); if (eq < 0) continue;
                    string k = raw.Substring(0, eq), v = raw.Substring(eq + 1);
                    switch (k)
                    {
                        case "version": d.Version = int.Parse(v, Inv); break;
                        case "level": d.Level = int.Parse(v, Inv); break;
                        case "xp": d.Xp = float.Parse(v, Inv); break;
                        case "points": d.SkillPoints = int.Parse(v, Inv); break;
                        case "gold": d.Gold = int.Parse(v, Inv); break;
                        case "materials": d.Materials = int.Parse(v, Inv); break;
                        case "health": d.HealthFraction = float.Parse(v, Inv); break;
                        case "map": d.Map = v; break;
                        case "tree": { var t = v.Split(':'); d.Tree[t[0]] = int.Parse(t[1], Inv); break; }
                        case "bag": d.Bag.Add(ParseItem(v)); break;
                        case "quest": { int bar = v.IndexOf('|'); if (bar > 0) d.Quests[v.Substring(0, bar)] = v.Substring(bar + 1); break; }
                        case "eq": d.Equipped.Add(ParseItem(v)); break;
                    }
                }
            }
            catch (Exception e) { error = "parse: " + e.Message; return null; }
            if (d.Version > CurrentVersion) { error = $"save version {d.Version} is newer than the game ({CurrentVersion})"; return null; }
            if (d.Level < 1 || d.Level > Progression.MaxLevel || d.Gold < 0 || d.SkillPoints < 0) { error = "values out of range"; return null; }
            return d;
        }

        /// <summary>Atomic write with one backup generation.</summary>
        public static void WriteFile(string path, SaveData d)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var tmp = path + ".tmp"; var bak = path + ".bak";
            File.WriteAllText(tmp, d.Serialize(), Encoding.UTF8);
            if (File.Exists(path)) { if (File.Exists(bak)) File.Delete(bak); File.Move(path, bak); }
            File.Move(tmp, path);
        }

        /// <summary>Load the save, or the backup if the save is bad. source = "save" | "backup" | "none".</summary>
        public static SaveData ReadFile(string path, out string source, out string error)
        {
            source = "none"; error = "";
            if (File.Exists(path)) { var d = Parse(File.ReadAllText(path, Encoding.UTF8), out error); if (d != null) { source = "save"; return d; } }
            var bak = path + ".bak";
            if (File.Exists(bak)) { var d = Parse(File.ReadAllText(bak, Encoding.UTF8), out var e2); if (d != null) { source = "backup"; return d; } error += "; backup: " + e2; }
            return null;
        }
    }
}
