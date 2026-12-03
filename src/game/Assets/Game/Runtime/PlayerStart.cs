using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    public sealed class PlayerStart : MonoBehaviour
    {
        void OnDrawGizmos() { Gizmos.color = Color.green; Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(1f, 2f, 1f)); }
    }
}
