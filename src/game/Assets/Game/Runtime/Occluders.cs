using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TypeO
{
    /// <summary>
    /// Look pass L1 (2026-12-03): realistic firs and house roofs hid the hero (screenshot 10-shrine: hero not visible).
    /// Like every isometric ARPG, whatever stands between the camera and the hero gets out of the way: a sphere cast
    /// along the line of sight finds trees (capsule collider + LODGroup) and MegaKit houses; their renderers switch to
    /// "shadows only" (the shadow stays on the ground, so the world does not pop) and come back 0.3 s after leaving the line.
    /// For houses only the roof, gables and chimney go (walls stay: you see into the street, not through buildings).
    /// </summary>
    public sealed class Occluders : MonoBehaviour
    {
        readonly Dictionary<Renderer, (ShadowCastingMode mode, float until)> _hidden = new Dictionary<Renderer, (ShadowCastingMode, float)>();
        readonly List<Renderer> _back = new List<Renderer>();
        readonly RaycastHit[] _hits = new RaycastHit[32];
        public static int Hidden;   // renderers hidden right now (game test / debugging)

        void LateUpdate()
        {
            var pc = PlayerController.Instance; var cam = Camera.main;
            if (pc == null || cam == null) return;
            Vector3 from = cam.transform.position, to = pc.transform.position + Vector3.up * 1.1f, d = to - from;
            float dist = d.magnitude; if (dist < 1f) return;
            // crown-sized sphere: the trees' colliders are only the trunk, their crowns are ~3 m wide (first version missed them)
            int n = Physics.SphereCastNonAlloc(from, 2.8f, d / dist, _hits, dist - 0.5f, ~0, QueryTriggerInteraction.Ignore);
            float now = Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider; if (col == null) continue;
                if (col is CapsuleCollider && col.GetComponentInParent<LODGroup>() != null) Hide(col.GetComponentInParent<LODGroup>().gameObject, now, false);
                else if (col is BoxCollider && col.name.EndsWith("(MegaKit)")) Hide(col.gameObject, now, true);
            }
            _back.Clear();
            foreach (var kv in _hidden) if (kv.Value.until < now) _back.Add(kv.Key);
            foreach (var r in _back) { if (r != null) r.shadowCastingMode = _hidden[r].mode; _hidden.Remove(r); }
            Hidden = _hidden.Count;
        }

        void Hide(GameObject root, float now, bool roofOnly)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (roofOnly && !(r.name.StartsWith("Roof_") || r.name.StartsWith("Prop_Chimney") || (r.transform.parent != null && (r.transform.parent.name.StartsWith("Roof_") || r.transform.parent.name.StartsWith("Prop_Chimney"))))) continue;
                if (_hidden.TryGetValue(r, out var h)) { _hidden[r] = (h.mode, now + 0.3f); continue; }
                _hidden[r] = (r.shadowCastingMode, now + 0.3f);
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }
    }
}
