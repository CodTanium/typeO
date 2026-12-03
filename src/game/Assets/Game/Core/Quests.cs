using System;
using System.Collections.Generic;
using System.Linq;

namespace TypeO.Core
{
    public enum ObjectiveKind { Kill, ClearCamp, Reach, Talk }
    public enum QuestState { Available, Active, ReadyToTurnIn, Done }

    [Serializable]
    public sealed class Objective
    {
        public ObjectiveKind Kind; public string Target = ""; public int Need = 1; public int Have;
        public string Text = "";
        public bool Complete => Have >= Need;
    }

    [Serializable]
    public sealed class QuestDef
    {
        public string Id = "", Title = "", Giver = "", TurnIn = "", Intro = "", Outro = "";
        public string Requires = "";        // previous quest id (chain)
        public int Xp = 100, Gold = 50;
        public List<Objective> Objectives = new List<Objective>();
    }

    /// <summary>
    /// Quest log (guide Part 13): quests come from NPCs, objectives count game events (kills, camps cleared, places reached,
    /// NPCs talked to), then the quest is turned in for xp + gold. Quest chains via Requires. Pure data, tested in CoreTests.
    /// </summary>
    public sealed class QuestLog
    {
        public readonly Dictionary<string, QuestDef> Defs = new Dictionary<string, QuestDef>();
        public readonly Dictionary<string, QuestState> State = new Dictionary<string, QuestState>();
        public event Action<QuestDef> Updated, Completed;

        public QuestLog(IEnumerable<QuestDef> defs) { foreach (var d in defs) { Defs[d.Id] = d; State[d.Id] = QuestState.Available; } }

        public QuestState Get(string id) => State.TryGetValue(id, out var s) ? s : QuestState.Available;
        public bool CanStart(string id) => Defs.ContainsKey(id) && Get(id) == QuestState.Available && (Defs[id].Requires == "" || Get(Defs[id].Requires) == QuestState.Done);
        public IEnumerable<QuestDef> Active => Defs.Values.Where(d => Get(d.Id) == QuestState.Active || Get(d.Id) == QuestState.ReadyToTurnIn);
        /// <summary>What an NPC can do now: a quest to give, or one to take back.</summary>
        public QuestDef OfferFrom(string npc) => Defs.Values.FirstOrDefault(d => d.Giver == npc && CanStart(d.Id));
        public QuestDef TurnInAt(string npc) => Defs.Values.FirstOrDefault(d => (d.TurnIn == "" ? d.Giver : d.TurnIn) == npc && Get(d.Id) == QuestState.ReadyToTurnIn);

        public bool Start(string id)
        {
            if (!CanStart(id)) return false;
            State[id] = QuestState.Active; Recheck(Defs[id]); Updated?.Invoke(Defs[id]); return true;
        }

        public void Event(ObjectiveKind kind, string target, int amount = 1)
        {
            foreach (var d in Defs.Values)
            {
                if (Get(d.Id) != QuestState.Active) continue;
                bool changed = false;
                foreach (var o in d.Objectives)
                    if (o.Kind == kind && (o.Target == target || o.Target == "*") && !o.Complete) { o.Have = Math.Min(o.Need, o.Have + amount); changed = true; }
                if (changed) { Recheck(d); Updated?.Invoke(d); }
            }
        }

        void Recheck(QuestDef d) { if (d.Objectives.All(o => o.Complete)) State[d.Id] = QuestState.ReadyToTurnIn; }

        /// <summary>Turn in: returns the reward (0,0 if not ready).</summary>
        public (int xp, int gold) TurnIn(string id)
        {
            if (Get(id) != QuestState.ReadyToTurnIn) return (0, 0);
            State[id] = QuestState.Done; Completed?.Invoke(Defs[id]);
            return (Defs[id].Xp, Defs[id].Gold);
        }

        /// <summary>Save format: "id:state:have,have,..." per quest.</summary>
        public Dictionary<string, string> Snapshot() => Defs.Values.ToDictionary(d => d.Id, d => $"{(int)Get(d.Id)}:{string.Join(",", d.Objectives.Select(o => o.Have))}");
        public void Restore(Dictionary<string, string> snap)
        {
            foreach (var kv in snap)
            {
                if (!Defs.TryGetValue(kv.Key, out var d)) continue;
                var parts = kv.Value.Split(':'); State[kv.Key] = (QuestState)int.Parse(parts[0]);
                var haves = parts.Length > 1 && parts[1] != "" ? parts[1].Split(',') : new string[0];
                for (int i = 0; i < d.Objectives.Count && i < haves.Length; i++) d.Objectives[i].Have = int.Parse(haves[i]);
            }
        }

        /// <summary>Main + side quests built from a generated world (names of real places in it).</summary>
        public static List<QuestDef> ForWorld(WorldLayout w)
        {
            var camps = w.Places.Where(p => p.Kind == PlaceKind.Camp).OrderBy(p => p.Tier).ThenBy(p => Math.Abs(p.X - w.Village.X) + Math.Abs(p.Z - w.Village.Z)).ToList();
            var dungeon = w.Places.FirstOrDefault(p => p.Kind == PlaceKind.Dungeon);
            var q = new List<QuestDef>();
            QuestDef Q(string id, string title, string giver, string req, int xp, string intro, string outro, params Objective[] objs)
            { var d = new QuestDef { Id = id, Title = title, Giver = giver, Requires = req, Xp = xp, Gold = xp / 2, Intro = intro, Outro = outro }; d.Objectives.AddRange(objs); q.Add(d); return d; }
            Objective O(ObjectiveKind k, string t, int n, string text) => new Objective { Kind = k, Target = t, Need = n, Text = text };

            if (camps.Count > 0)
                Q("main1", "Smoke on the Road", "elder", "", 150, $"Raiders burn our carts. Their fires rise from {camps[0].Name}. Put an end to it.", "The road breathes again. But they were fleeing something...",
                  O(ObjectiveKind.ClearCamp, camps[0].Id.ToString(), 1, $"Clear {camps[0].Name}"));
            if (camps.Count > 2)
                Q("main2", "What They Fled", "elder", "main1", 300, $"Scouts saw the dead walking near {camps[2].Name}. Find out what drives them.", "Bones that walk... the Abbey bells rang again last night.",
                  O(ObjectiveKind.ClearCamp, camps[2].Id.ToString(), 1, $"Clear {camps[2].Name}"), O(ObjectiveKind.Kill, "thrall", 10, "Destroy 10 Bone Thralls"));
            if (dungeon != null)
                Q("main3", "The Sunken Abbey", "elder", "main2", 600, $"Go to {dungeon.Name}. Descend. Silence the Abbot.", "It is done. For now, Thornwick sleeps.",
                  O(ObjectiveKind.Reach, dungeon.Id.ToString(), 1, $"Find {dungeon.Name}"), O(ObjectiveKind.Kill, "warden_of_ash", 1, "Slay the Ashen Abbot"));
            Q("side_hunt", "Thin the Hollow", "captain", "", 120, "Husks wander too close to the walls. Twenty fewer and my men can sleep.", "Good work. The watch thanks you.",
              O(ObjectiveKind.Kill, "husk", 20, "Kill 20 Hollow Husks"));
            if (camps.Count > 4)
                Q("side_camps", "No Fires but Ours", "captain", "side_hunt", 400, "Three more camps. Burn them out.", "The night is quieter. You have my respect.",
                  O(ObjectiveKind.ClearCamp, "*", 3, "Clear any 3 camps"));
            Q("side_brute", "The Mire Brute", "healer", "", 250, "A brute crushed my brother's leg. Bring it down, and I will teach you my remedies.", "Thank you. Take these potions.",
              O(ObjectiveKind.Kill, "brute", 1, "Kill a Mire Brute"));
            Q("side_talk", "Words for the Smith", "healer", "", 60, "Tell Garran the smith I need nails. He never listens to me.", "He said that? Hm. Thank you anyway.",
              O(ObjectiveKind.Talk, "smith", 1, "Talk to Garran the smith"));
            return q;
        }
    }
}
