using System.Collections.Generic;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Placeholder effects built from procedural meshes (graphics come later): slash arcs, rings, ground telegraphs.
    /// Materials live in Resources/Materials (made by the arena builder) so builds always include them.
    /// </summary>
    public static class Fx
    {
        static Material _add, _tele;
        static readonly Dictionary<int, Mesh> _sectors = new Dictionary<int, Mesh>();

        public static Material AddMat => _add != null ? _add : (_add = LoadOrMake("Materials/FxAdditive", new Color(1f, 0.8f, 0.5f, 0.6f)));
        public static Material TeleMat => _tele != null ? _tele : (_tele = LoadOrMake("Materials/FxTelegraph", new Color(1f, 0.15f, 0.05f, 0.45f)));

        static Material LoadOrMake(string path, Color c)
        {
            var m = Resources.Load<Material>(path);
            if (m != null) return new Material(m);
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            m = new Material(sh); m.color = c; return m;
        }

        /// <summary>Flat circle sector (arc) on the ground, pointing +Z. 360 = full disc.</summary>
        public static Mesh Sector(float arcDeg)
        {
            int key = Mathf.RoundToInt(arcDeg);
            if (_sectors.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            int seg = Mathf.Max(8, key / 6);
            var v = new Vector3[seg + 2]; var tris = new int[seg * 3];
            v[0] = Vector3.zero;
            float half = arcDeg * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= seg; i++)
            {
                float a = -half + 2f * half * i / seg;
                v[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
            for (int i = 0; i < seg; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
            mesh = new Mesh { name = $"sector{key}", vertices = v, triangles = tris };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _sectors[key] = mesh;
            return mesh;
        }

        public static GameObject Shape(Vector3 pos, Vector3 fwd, float radius, float arcDeg, Material mat, Color color, float life)
        {
            var go = new GameObject("fx");
            go.transform.position = pos + Vector3.up * 0.06f;
            fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(fwd.normalized);
            go.transform.localScale = new Vector3(radius, 1f, radius);
            go.AddComponent<MeshFilter>().sharedMesh = Sector(arcDeg);
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var f = go.AddComponent<FxFade>(); f.Life = life; f.Color = color;
            return go;
        }

        public static void Slash(Vector3 pos, Vector3 fwd, float range, float arc, float weight)
            => Shape(pos, fwd, range, arc, AddMat, Color.Lerp(new Color(1f, 0.9f, 0.7f, 0.5f), new Color(1f, 0.5f, 0.2f, 0.8f), weight), 0.12f + 0.1f * weight);

        public static void Ring(Vector3 pos, float radius, Color c) => Shape(pos, Vector3.forward, radius, 360f, AddMat, c, 0.3f);
    }
}
