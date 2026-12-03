using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Village houses from the owner's Quaternius Medieval Village MegaKit (CC0, 2026-12-03). Measured from the kit's
    /// OBJ files: walls are 2 m wide on a 3 m storey, outside face = +Z (shutters sit there); windows, shutters and frames
    /// share the wall's origin; roofs Roof_RoundTiles_WxD cover a W (x) by D (z) footprint with the ridge along z, closed
    /// by Roof_Front_Brick&lt;W&gt; gables. A house = stone footing + 1-2 storeys of walls (door in front, windows with a warm
    /// glow, some shutters) + corner posts + roof + gables + chimney. Returns false when the kit is missing (old houses then).
    /// </summary>
    public static class MegaKit
    {
        const float Storey = 3f, Seg = 2f;
        static readonly Dictionary<string, GameObject> Cache = new Dictionary<string, GameObject>();
        public static int Houses, Pieces;
        public static float LastHalfDepth, LastHalfWidth;

        static GameObject Prefab(string name)
        {
            if (Cache.TryGetValue(name, out var p)) return p;
            p = null;
            foreach (var g in AssetDatabase.FindAssets(name + " t:Model", new[] { "Assets/ThirdParty/quaternius-medieval-village-megakit" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(path) == name) { p = AssetDatabase.LoadAssetAtPath<GameObject>(path); break; }
            }
            return Cache[name] = p;
        }

        public static bool Available => Prefab("Wall_Plaster_Straight") != null && Prefab("Roof_RoundTiles_6x8") != null;

        /// <summary>
        /// Import unit -> metres: a straight wall is 2 m wide (measured from the OBJ). The FBX files can come in at another
        /// unit (first build 2026-12-03: walls nearly invisible, only the footing showed), so measure once and scale all pieces.
        /// </summary>
        static float _k = -1f;
        public static float K
        {
            get
            {
                if (_k > 0f) return _k;
                var pf = Prefab("Wall_Plaster_Straight"); _k = 1f;
                if (pf != null)
                {
                    var tmp = (GameObject)PrefabUtility.InstantiatePrefab(pf); tmp.transform.position = Vector3.zero;   // keep the import rotation (-90 X from Blender) and scale
                    var b = Bounds(tmp); Object.DestroyImmediate(tmp);
                    float wdt = b.size.x;   // width along x (the import rotation turns y/z, never x)
                    if (wdt > 0.001f) _k = 2f / wdt;
                    Debug.Log($"[world] MegaKit wall measures {wdt:0.###} units -> scale {_k:0.###}");
                }
                return _k;
            }
        }

        static GameObject Piece(string name, Transform parent, Vector3 localPos, float yaw)
        {
            var pf = Prefab(name); if (pf == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            // keep the model's own import rotation/scale (Blender Z-up: -90 X on the root) and add our yaw + unit scale on top;
            // first build wiped the rotation: every wall lay flat on the ground
            go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * pf.transform.localRotation; go.transform.localScale = pf.transform.localScale * K;
            MonsterRigs.Retexture(go, Path.GetDirectoryName(AssetDatabase.GetAssetPath(pf)));
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            go.isStatic = true; foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            Pieces++;
            return go;
        }

        static readonly (int w, int d, int floors)[] Sizes = { (6, 8, 2), (6, 6, 1), (8, 8, 2), (4, 6, 1), (6, 10, 1), (8, 10, 2), (6, 8, 1), (4, 4, 1) };

        /// <summary>One house at 'pos' (ground), front (door) = rot * forward. 'glow' = window light material, 'footing' = stone.</summary>
        public static bool House(Transform parent, Vector3 pos, Quaternion rot, int seed, Material glow, Material footing)
        {
            if (!Available) return false;
            var (W, D, floors) = Sizes[seed % Sizes.Length];
            LastHalfDepth = D * 0.5f; LastHalfWidth = W * 0.5f;
            bool brick = seed % 3 == 1;
            var h = new GameObject("House " + seed + " (MegaKit)").transform; h.SetParent(parent); h.position = pos; h.rotation = rot;
            const float foot = 0.3f;
            if (footing != null)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Cube); f.name = "Footing"; f.transform.SetParent(h, false);
                f.transform.localPosition = new Vector3(0, foot - 0.55f, 0); f.transform.localScale = new Vector3(W + 0.5f, 1.1f, D + 0.5f);
                f.GetComponent<Renderer>().sharedMaterial = footing; Object.DestroyImmediate(f.GetComponent<Collider>()); f.isStatic = true;
            }
            // sides: centre direction (outside normal), wall yaw (outside face +Z -> normal), segments, half extent
            var sides = new[] { (n: Vector3.forward, yaw: 0f, segs: W / 2, half: D * 0.5f, along: Vector3.right),
                                (n: Vector3.back, yaw: 180f, segs: W / 2, half: D * 0.5f, along: Vector3.left),
                                (n: Vector3.right, yaw: 90f, segs: D / 2, half: W * 0.5f, along: Vector3.back),
                                (n: Vector3.left, yaw: -90f, segs: D / 2, half: W * 0.5f, along: Vector3.forward) };
            int doorSeg = (W / 2 - 1) / 2;
            for (int fl = 0; fl < floors; fl++)
            {
                float y = foot + fl * Storey;
                string plain = fl == 0 ? (brick ? "Wall_UnevenBrick_Straight" : "Wall_Plaster_Straight") : (seed % 2 == 0 ? "Wall_Plaster_WoodGrid" : "Wall_Plaster_Straight");
                string winWall = fl == 0 && brick ? "Wall_UnevenBrick_Window_Wide_Round" : (seed + fl) % 2 == 0 ? "Wall_Plaster_Window_Wide_Round" : "Wall_Plaster_Window_Thin_Round";
                bool wide = winWall.Contains("Wide");
                for (int s = 0; s < 4; s++)
                {
                    var sd = sides[s];
                    for (int i = 0; i < sd.segs; i++)
                    {
                        var c = sd.n * sd.half + sd.along * ((i - (sd.segs - 1) * 0.5f) * Seg) + Vector3.up * y;
                        bool door = fl == 0 && s == 0 && i == doorSeg;
                        bool window = !door && (i + s + fl + seed) % 2 == 0;
                        string name = door ? (brick ? "Wall_UnevenBrick_Door_Round" : "Wall_Plaster_Door_Round") : window ? winWall : plain;
                        var wall = Piece(name, h, c, sd.yaw) ?? Piece(plain, h, c, sd.yaw);
                        if (wall == null) continue;
                        if (door)
                        {
                            var dr = Piece("Door_1_Round", h, c, sd.yaw);
                            if (dr != null) CenterOn(dr, wall.transform);
                            Piece("DoorFrame_Round_WoodDark", h, c, sd.yaw);
                        }
                        else if (window)
                        {
                            Piece(wide ? "Window_Wide_Round1" : "Window_Thin_Round1", h, c, sd.yaw);
                            if ((i + seed) % 3 == 0) Piece(wide ? "WindowShutters_Wide_Round_Open" : "WindowShutters_Thin_Round_Open", h, c, sd.yaw);
                            if (glow != null && (i + s + seed) % 3 != 2)   // warm light behind the glass (some rooms dark)
                            {
                                var q = GameObject.CreatePrimitive(PrimitiveType.Cube); q.name = "Glow"; q.transform.SetParent(h, false);
                                var wr = Quaternion.Euler(0f, sd.yaw, 0f); q.transform.localPosition = c + wr * new Vector3(0, 1.85f, -0.12f); q.transform.localRotation = wr; q.transform.localScale = new Vector3(wide ? 1.25f : 0.8f, 1.6f, 0.04f);
                                q.GetComponent<Renderer>().sharedMaterial = glow; Object.DestroyImmediate(q.GetComponent<Collider>()); q.isStatic = true;
                            }
                        }
                    }
                }
                foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                    Piece(brick && fl == 0 ? "Corner_Exterior_Brick" : "Corner_Exterior_Wood", h, new Vector3(sx * W * 0.5f, y, sz * D * 0.5f), sx > 0 ? (sz > 0 ? 0f : 90f) : (sz > 0 ? -90f : 180f));
            }
            float top = foot + floors * Storey;
            var roof = Piece($"Roof_RoundTiles_{W}x{D}", h, new Vector3(0, top, 0), 0f);
            if (roof == null) Piece("Roof_RoundTiles_6x8", h, new Vector3(0, top, 0), 0f);
            Piece($"Roof_Front_Brick{W}", h, new Vector3(0, top, D * 0.5f), 0f);
            Piece($"Roof_Front_Brick{W}", h, new Vector3(0, top, -D * 0.5f), 180f);
            Piece(seed % 2 == 0 ? "Prop_Chimney" : "Prop_Chimney2", h, new Vector3(W * 0.5f - 1.1f, top - 0.3f, -D * 0.25f), 0f);
            var col = h.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, top * 0.5f, 0); col.size = new Vector3(W + 0.4f, top, D + 0.4f);
            Houses++;
            return true;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        /// <summary>Door leaves pivot on their hinge: slide the leaf so it is centred in the wall's opening (x only).</summary>
        static void CenterOn(GameObject leaf, Transform wall)
        {
            var b = Bounds(leaf);
            var local = wall.InverseTransformPoint(b.center);
            leaf.transform.position -= wall.TransformVector(new Vector3(local.x, 0f, 0f));
        }
    }
}
