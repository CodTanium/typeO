using System.Collections.Generic;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Draws the terrain's detail plants (grass, ferns, nettles) with GPU instancing, near the hero only.
    /// Why: in this URP setup the terrain's own detail renderer drew nothing although the plant data was there
    /// (test: 100+ plants within 20 m, none on screen). The data stays in the terrain, so the owner still paints plants
    /// with the normal terrain detail brush; this component only does the drawing. Added by WorldInfo.
    /// Plants are bucketed into 16 m chunks once; each frame the chunks within Radius are drawn, 1023 per call.
    /// </summary>
    public sealed class GroundCover : MonoBehaviour
    {
        public float Radius = 32f, FullDensity = 20f;   // beyond FullDensity every 2nd plant only
        public static int Drawn { get; private set; }   // plants drawn last frame (game test)
        const float Chunk = 16f;

        struct Kind { public Mesh Mesh; public Material Mat; public Dictionary<Vector2Int, List<Matrix4x4>> Chunks; }
        readonly List<Kind> _kinds = new List<Kind>();
        readonly Matrix4x4[] _batch = new Matrix4x4[1023];
        RenderParams _rp;

        void Start()
        {
            var t = Terrain.activeTerrain; if (t == null) { enabled = false; return; }
            var td = t.terrainData; var tp = t.transform.position;
            int res = td.detailResolution; float cell = td.size.x / res;
            var rng = new System.Random(7);
            var protos = td.detailPrototypes;
            for (int k = 0; k < protos.Length; k++)
            {
                var p = protos[k]; if (p.prototype == null) continue;
                var mf = p.prototype.GetComponentInChildren<MeshFilter>(); var mr = p.prototype.GetComponentInChildren<MeshRenderer>();
                if (mf == null || mr == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                var mat = new Material(mr.sharedMaterial) { enableInstancing = true };
                var kind = new Kind { Mesh = mf.sharedMesh, Mat = mat, Chunks = new Dictionary<Vector2Int, List<Matrix4x4>>() };
                var layer = td.GetDetailLayer(0, 0, res, res, k);
                for (int z = 0; z < res; z++)
                    for (int x = 0; x < res; x++)
                    {
                        int n = layer[z, x];
                        for (int i = 0; i < n; i++)
                        {
                            float wx = tp.x + (x + (float)rng.NextDouble()) * cell, wz = tp.z + (z + (float)rng.NextDouble()) * cell;
                            var pos = new Vector3(wx, 0f, wz); pos.y = t.SampleHeight(pos) + tp.y - 0.03f;
                            float s = Mathf.Lerp(p.minHeight, p.maxHeight, (float)rng.NextDouble());
                            var m = Matrix4x4.TRS(pos, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(s, s, s));
                            var key = new Vector2Int(Mathf.FloorToInt(wx / Chunk), Mathf.FloorToInt(wz / Chunk));
                            if (!kind.Chunks.TryGetValue(key, out var list)) kind.Chunks[key] = list = new List<Matrix4x4>();
                            list.Add(m);
                        }
                    }
                _kinds.Add(kind);
            }
            t.detailObjectDistance = 0f;   // never draw twice if the terrain renderer starts working
            if (_kinds.Count == 0) return;
            // the RenderParams(Material) constructor sets renderingLayerMask etc.; "new RenderParams { }" leaves it 0 and URP draws nothing
            _rp = new RenderParams(_kinds[0].Mat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true };
        }

        void Update()
        {
            var pc = PlayerController.Instance; if (pc == null || _kinds.Count == 0) return;
            var c = pc.transform.position; int r = Mathf.CeilToInt(Radius / Chunk);
            var cc = new Vector2Int(Mathf.FloorToInt(c.x / Chunk), Mathf.FloorToInt(c.z / Chunk));
            int drawn = 0;
            _rp.worldBounds = new Bounds(c, new Vector3(Radius * 2f + Chunk * 2f, 60f, Radius * 2f + Chunk * 2f));   // explicit: default bounds cull everything
            foreach (var k in _kinds)
            {
                _rp.material = k.Mat; int n = 0;
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (!k.Chunks.TryGetValue(new Vector2Int(cc.x + dx, cc.y + dz), out var list)) continue;
                        float far = new Vector2((cc.x + dx + 0.5f) * Chunk - c.x, (cc.y + dz + 0.5f) * Chunk - c.z).magnitude;
                        if (far > Radius + Chunk) continue;
                        int step = far > FullDensity + Chunk * 0.5f ? 2 : 1;
                        for (int i = 0; i < list.Count; i += step)
                        {
                            _batch[n++] = list[i];
                            if (n == _batch.Length) { Graphics.RenderMeshInstanced(_rp, k.Mesh, 0, _batch, n); drawn += n; n = 0; }
                        }
                    }
                if (n > 0) { Graphics.RenderMeshInstanced(_rp, k.Mesh, 0, _batch, n); drawn += n; }
            }
            Drawn = drawn;
        }
    }
}
