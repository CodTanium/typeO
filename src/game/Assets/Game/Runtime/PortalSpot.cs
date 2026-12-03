using System.IO;
using TypeO.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TypeO
{
    /// <summary>Map-editor marker: a portal appears here on Play (GameDirector creates it).</summary>
    public sealed class PortalSpot : MonoBehaviour
    {
        public string Scene = "Dungeon"; public bool NewSeed = true;
        void OnDrawGizmos() { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, 1.2f); }
    }
}
