using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// A monster camp (map-editor marker). Spawns its pack only when the player comes near (keeps a big world fast),
    /// counts as cleared when all are dead (quest event), and respawns after a while when the player is far away.
    /// Tier 1..4 scales health/damage and adds elites. Edit Enemy/Count/Tier in the Inspector.
    /// </summary>
    public sealed class Camp : MonoBehaviour
    {
        public int CampId; public string CampName = "Camp"; public string EnemyId = "husk";
        public int Count = 6, Tier = 1; public float Radius = 10f, WakeRange = 70f, RespawnSeconds = 300f;
        public bool Roaming, Elite;   // roaming pack in the wild: no toast / quest / camp count, own size, leader only when Elite
        public static int PacksAwake;
        public bool Cleared { get; private set; }
        readonly List<EnemyBrain> _alive = new List<EnemyBrain>();
        bool _spawned; float _clearedAt;
        public static int CampsCleared;

        void Update()
        {
            var pc = PlayerController.Instance; if (pc == null) return;
            float d = Vector3.Distance(pc.transform.position, transform.position);
            if (!_spawned && !Cleared && d < WakeRange) SpawnPack();
            if (_spawned && !Cleared)
            {
                _alive.RemoveAll(e => e == null || !e.Actor.Alive);
                if (_alive.Count == 0)
                {
                    Cleared = true; _clearedAt = Time.time;
                    if (Roaming) { if (Random.value < 0.4f) LootDrop.Spawn(transform.position, false, false); }
                    else
                    {
                        CampsCleared++;
                        QuestBook.Event(ObjectiveKind.ClearCamp, CampId.ToString());
                        Hud.Toast($"{CampName} cleared!"); Sfx.Play("boss_phase", transform.position, 0.6f, 1.3f);
                        LootDrop.Spawn(transform.position, false, true);
                    }
                }
            }
            if (Cleared && Time.time - _clearedAt > RespawnSeconds && d > WakeRange * 1.5f) { Cleared = false; _spawned = false; }
        }

        public void SpawnPack()
        {
            _spawned = true;
            var rng = new Rng((uint)(CampId * 977 + Time.frameCount + 1));
            int n = Roaming ? Count : Count + Tier;
            if (Roaming) PacksAwake++;
            for (int i = 0; i < n; i++)
            {
                var off = Quaternion.Euler(0, i * 360f / n + rng.Range(-15f, 15f), 0) * Vector3.forward * rng.Range(Radius * 0.3f, Radius);
                string id = !Roaming && i % 4 == 3 && Tier >= 2 ? "archer" : EnemyId;
                _alive.Add(Spawner.SpawnEnemy(id, transform.position + off, null, null, Tier));
            }
            if (Roaming ? Elite : Tier >= 2) _alive.Add(Spawner.SpawnEnemy(EnemyId, transform.position, Elites.Roll(rng, Tier >= 3 ? 2 : 1), null, Tier));   // camp leader
        }

        void OnDrawGizmos() { Gizmos.color = new Color(1f, 0.3f, 0.1f); Gizmos.DrawWireSphere(transform.position, Radius); }
    }
}
