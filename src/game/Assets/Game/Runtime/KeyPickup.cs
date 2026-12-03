using System.Collections.Generic;
using System.Linq;
using TypeO.Core;
using Unity.AI.Navigation;
using UnityEngine;

namespace TypeO
{
    public sealed class KeyPickup : MonoBehaviour
    {
        public static KeyPickup Create(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Abbot's Key"; go.transform.position = pos + Vector3.up * 0.8f; go.transform.localScale = Vector3.one * 0.45f;
            go.GetComponent<MeshRenderer>().sharedMaterial = Fx.AddMat;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f)); go.GetComponent<MeshRenderer>().SetPropertyBlock(mpb);
            return go.AddComponent<KeyPickup>();
        }
        void Update()
        {
            transform.position += Vector3.up * Mathf.Sin(Time.time * 3f) * 0.002f;
            var pc = PlayerController.Instance; if (pc == null) return;
            var d = pc.transform.position - transform.position; d.y = 0f;
            if (d.magnitude < 1.2f) { DungeonBuilder.Current?.TakeKey(); Destroy(gameObject); }
        }
    }
}
