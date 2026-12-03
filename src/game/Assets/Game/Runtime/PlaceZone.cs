using System.Collections.Generic;
using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>Invisible area that sends a "Reach" quest event the first time the player enters (map-editor marker).</summary>
    public sealed class PlaceZone : MonoBehaviour
    {
        public int PlaceId; public string PlaceName = ""; public float Radius = 12f;
        bool _done;
        void Update()
        {
            if (_done) return;
            var pc = PlayerController.Instance; if (pc == null) return;
            if (Vector3.Distance(pc.transform.position, transform.position) > Radius) return;
            _done = true; QuestBook.Event(ObjectiveKind.Reach, PlaceId.ToString()); Hud.Toast("Discovered: " + PlaceName);
        }
        void OnDrawGizmos() { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, Radius); }
    }
}
