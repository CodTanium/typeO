using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// The player's quests for the whole session (survives scene changes). Built from the world layout the first time the
    /// world loads; listens to kills; NPCs, camps and place zones send their events here. Rewards go to the player.
    /// </summary>
    public static class QuestBook
    {
        public static QuestLog Log { get; private set; }
        public static System.Collections.Generic.Dictionary<string, string> Pending;   // from a save, applied when the log exists

        public static void EnsureFor(WorldLayout w)
        {
            if (Log != null) return;
            Log = new QuestLog(QuestLog.ForWorld(w));
            if (Pending != null) { Log.Restore(Pending); Pending = null; }
            Log.Updated += q => Hud.Toast($"Quest updated: {q.Title}");
            EnemyBrain.Killed += e => { if (e != null && e.Def != null) Log?.Event(ObjectiveKind.Kill, e.Def.Id); };
        }

        public static void Event(ObjectiveKind k, string target) => Log?.Event(k, target);

        public static void TurnIn(string id)
        {
            var pc = PlayerController.Instance; if (Log == null || pc == null) return;
            var (xp, gold) = Log.TurnIn(id);
            if (xp <= 0) return;
            pc.Progress.AddXp(xp); pc.Inventory.Gold += gold;
            Hud.Toast($"Quest complete! +{xp} xp, +{gold} gold"); Sfx.Play("key", pc.transform.position);
        }
    }
}
