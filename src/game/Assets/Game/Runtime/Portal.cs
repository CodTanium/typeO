using System.IO;
using TypeO.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TypeO
{
    /// <summary>Walk into it to travel (arena -> dungeon with a new seed, dungeon exit -> arena).</summary>
    public sealed class Portal : MonoBehaviour
    {
        public string Scene = "Dungeon"; public bool NewSeed = true; public float Radius = 1.5f;
        float _armed = 1f;   // ignore the first second so arriving on a portal does not bounce
        void Update()
        {
            transform.Rotate(0f, 60f * Time.deltaTime, 0f);
            if ((_armed -= Time.deltaTime) > 0f) return;
            var pc = PlayerController.Instance;
            if (pc == null || !pc.Actor.Alive) return;
            var d = pc.transform.position - transform.position; d.y = 0f;
            if (d.magnitude > Radius) return;
            if (NewSeed) Session.DungeonSeed = Random.Range(1, 100000);
            enabled = false;
            Session.Travel(Scene);
        }

        public static Portal Create(Vector3 pos, string scene, bool newSeed, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Portal to " + scene;
            go.transform.position = pos + Vector3.up * 0.05f; go.transform.localScale = new Vector3(2.4f, 0.05f, 2.4f);
            go.GetComponent<MeshRenderer>().sharedMaterial = Fx.AddMat;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); go.GetComponent<MeshRenderer>().SetPropertyBlock(mpb);
            var p = go.AddComponent<Portal>(); p.Scene = scene; p.NewSeed = newSeed;
            return p;
        }
    }
}
