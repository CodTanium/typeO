using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>
    /// Map-editor markers. Drop a SpawnPoint anywhere in a scene (GameObject > typeO > ...) and the game spawns it on Play.
    /// This is how maps stay editable by hand: geometry + markers, no code changes.
    /// </summary>
    public sealed class SpawnPoint : MonoBehaviour
    {
        public string EnemyId = "husk";
        public int Count = 1;
        public float Spread = 2f;
        public EliteAffix[] Affixes = new EliteAffix[0];
        public Transform[] Patrol = new Transform[0];
        void OnDrawGizmos()
        {
            Gizmos.color = EnemyId == "warden_of_ash" ? Color.magenta : Affixes.Length > 0 ? Color.yellow : Color.red;
            Gizmos.DrawWireSphere(transform.position + Vector3.up, Mathf.Max(0.5f, Spread));
        }
    }
}
